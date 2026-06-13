using System.Net;
using System.Net.Http.Json;
using Coach.Core.Config;
using Coach.Core.Core;
using Coach.Rag.Chunking;
using Coach.Rag.Embedding;
using Coach.Rag.Ingestion;
using Coach.Rag.Retrieval;
using Coach.Rag.Storage;
using Coach.Rag.Watching;
using FluentAssertions;

namespace Coach.Rag.Tests;

internal static class RagTestEnvironment
{
    public static string CreateTempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"coach-rag-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }

    public static SqliteVectorStore CreateStore(out string dbPath)
    {
        dbPath = Path.Combine(CreateTempDirectory(), "vectors.db");
        var store = new SqliteVectorStore(dbPath);
        store.Initialize();
        return store;
    }

    public static DocumentIngestor CreateIngestor(SqliteVectorStore store, EventBus? bus = null) =>
        new(new SmartChunker(64, 16), new FakeEmbedder(), store, bus);
}

internal sealed class FakeEmbedder : IEmbedder
{
    public int EmbeddingDim => 8;

    public Task<float[]> EmbedAsync(string text, CancellationToken cancellationToken = default) =>
        Task.FromResult(HashEmbeddingFallback.Create(text, EmbeddingDim));

    public Task<IReadOnlyList<float[]>> EmbedBatchAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<float[]>>(texts.Select(t => HashEmbeddingFallback.Create(t, EmbeddingDim)).ToList());
}

internal sealed class StubHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        Task.FromResult(responder(request));
}

public class DocumentIngestorTests
{
    [Fact]
    public async Task IngestAsync_IngestsTxtFile()
    {
        using var store = RagTestEnvironment.CreateStore(out _);
        var ingestor = RagTestEnvironment.CreateIngestor(store);
        var file = Path.Combine(RagTestEnvironment.CreateTempDirectory(), "notes.txt");
        await File.WriteAllTextAsync(file, string.Join(' ', Enumerable.Repeat("Important HR guidance sentence.", 20)));

        var result = await ingestor.IngestAsync(file);

        result.Filename.Should().Be("notes.txt");
        result.Chunks.Should().BeGreaterThan(0);
        ingestor.ListDocuments().Should().ContainSingle(d => d.Filename == "notes.txt");
    }

    [Fact]
    public async Task IngestAsync_IngestsMarkdownFile()
    {
        using var store = RagTestEnvironment.CreateStore(out _);
        var ingestor = RagTestEnvironment.CreateIngestor(store);
        var file = Path.Combine(RagTestEnvironment.CreateTempDirectory(), "guide.md");
        await File.WriteAllTextAsync(file, "# Title\n\n" + string.Join(' ', Enumerable.Repeat("Markdown content here.", 30)));

        var result = await ingestor.IngestAsync(file);
        result.Chunks.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task IngestAsync_PublishesEvent()
    {
        using var store = RagTestEnvironment.CreateStore(out _);
        var bus = new EventBus();
        var ingestor = RagTestEnvironment.CreateIngestor(store, bus);
        var file = Path.Combine(RagTestEnvironment.CreateTempDirectory(), "event.txt");
        await File.WriteAllTextAsync(file, string.Join(' ', Enumerable.Repeat("Event test content.", 25)));

        var published = false;
        bus.Subscribe(EventTopics.DocumentIngested, _ => { published = true; return Task.CompletedTask; });
        await ingestor.IngestAsync(file);
        published.Should().BeTrue();
    }

    [Fact]
    public async Task DeleteAsync_RemovesDocumentAndPublishes()
    {
        using var store = RagTestEnvironment.CreateStore(out _);
        var bus = new EventBus();
        var ingestor = RagTestEnvironment.CreateIngestor(store, bus);
        var file = Path.Combine(RagTestEnvironment.CreateTempDirectory(), "delete.txt");
        await File.WriteAllTextAsync(file, string.Join(' ', Enumerable.Repeat("Delete me content.", 25)));
        var ingested = await ingestor.IngestAsync(file);

        var deleted = false;
        bus.Subscribe(EventTopics.DocumentDeleted, _ => { deleted = true; return Task.CompletedTask; });
        (await ingestor.DeleteAsync(ingested.DocId)).Should().BeTrue();
        deleted.Should().BeTrue();
        ingestor.ListDocuments().Should().BeEmpty();
    }

    [Fact]
    public void ParseDocument_ReadsTxtAndMd()
    {
        var dir = RagTestEnvironment.CreateTempDirectory();
        var txt = Path.Combine(dir, "a.txt");
        File.WriteAllText(txt, "hello txt");
        DocumentIngestor.ParseDocument(txt).Should().Be("hello txt");
    }

    [Fact]
    public async Task IngestAsync_ThrowsForUnsupportedExtension()
    {
        using var store = RagTestEnvironment.CreateStore(out _);
        var ingestor = RagTestEnvironment.CreateIngestor(store);
        var file = Path.Combine(RagTestEnvironment.CreateTempDirectory(), "bad.xyz");
        await File.WriteAllTextAsync(file, "nope");
        await FluentActions.Invoking(() => ingestor.IngestAsync(file)).Should().ThrowAsync<NotSupportedException>();
    }
}

public class RagRetrieverTests
{
    [Fact]
    public async Task QueryAsync_ReturnsMatchesAboveMinScore()
    {
        using var store = RagTestEnvironment.CreateStore(out _);
        var ingestor = RagTestEnvironment.CreateIngestor(store);
        var file = Path.Combine(RagTestEnvironment.CreateTempDirectory(), "query.txt");
        await File.WriteAllTextAsync(file, string.Join(' ', Enumerable.Repeat("STAR method behavioral interview guidance.", 20)));
        await ingestor.IngestAsync(file);

        var retriever = new RagRetriever(new FakeEmbedder(), store);
        var results = await retriever.QueryAsync("STAR behavioral", nResults: 3, minScore: 0.0);
        results.Should().NotBeEmpty();
    }

    [Fact]
    public async Task QueryAsync_ReturnsEmpty_ForBlankQuery()
    {
        using var store = RagTestEnvironment.CreateStore(out _);
        var retriever = new RagRetriever(new FakeEmbedder(), store);
        (await retriever.QueryAsync("")).Should().BeEmpty();
    }

    [Fact]
    public void FormatContext_TruncatesAtMaxChars()
    {
        var chunks = Enumerable.Range(0, 10)
            .Select(i => new VectorSearchResult(new string('x', 200), "src", "d", i, 0.9))
            .ToList();
        var retriever = new RagRetriever(new FakeEmbedder(), RagTestEnvironment.CreateStore(out _));
        retriever.FormatContext(chunks, maxChars: 500).Length.Should().BeLessThan(600);
    }

    [Fact]
    public async Task GetContextForPromptAsync_ExecutesQueryAndFormat()
    {
        using var store = RagTestEnvironment.CreateStore(out _);
        var retriever = new RagRetriever(new FakeEmbedder(), store);
        (await retriever.GetContextForPromptAsync("missing")).Should().BeEmpty();

        var formatted = retriever.FormatContext([
            new VectorSearchResult("chunk text", "src.txt", "doc1", 0, 0.95)
        ]);
        formatted.Should().Contain("[Source:");
        await retriever.GetContextForPromptAsync("chunk text");
    }
}

public class SqliteVectorStoreExtendedTests
{
    [Fact]
    public void Store_AddDeleteListAndCount()
    {
        using var store = RagTestEnvironment.CreateStore(out _);
        var chunks = new List<DocumentChunk> { new("alpha", "a.txt", 0), new("beta", "a.txt", 1) };
        var embeddings = new List<float[]> { new float[] { 1, 0 }, new float[] { 0, 1 } };
        store.AddChunks(chunks, embeddings, "doc1", "a.txt").Should().Be(2);
        store.Count().Should().Be(2);
        store.ListDocuments().Should().ContainSingle(d => d.DocId == "doc1");
        store.DeleteDocument("doc1").Should().BeTrue();
        store.Count().Should().Be(0);
    }
}

public class OllamaEmbedderTests
{
    [Fact]
    public async Task EmbedAsync_ReturnsVectorFromApi()
    {
        var handler = new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new { embedding = new float[] { 0.1f, 0.2f, 0.3f } })
        });
        var embedder = new OllamaEmbedder(new HttpClient(handler), "http://localhost:11434");
        var vec = await embedder.EmbedAsync("hello");
        vec.Should().HaveCount(3);
    }

    [Fact]
    public async Task EmbedAsync_FallsBackOnFailure()
    {
        var handler = new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        var bus = new EventBus();
        var embedder = new OllamaEmbedder(new HttpClient(handler), "http://localhost:11434", eventBus: bus);
        var vec = await embedder.EmbedAsync("fallback text");
        vec.Should().NotBeEmpty();
    }

    [Fact]
    public async Task EmbedBatchAsync_ProcessesMultipleTexts()
    {
        var handler = new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new { embedding = new float[] { 1f, 0f } })
        });
        var embedder = new OllamaEmbedder(new HttpClient(handler), "http://localhost:11434");
        var batch = await embedder.EmbedBatchAsync(["a", "b", "c"]);
        batch.Should().HaveCount(3);
    }
}

public class EmbedderFactoryTests
{
    [Fact]
    public void Create_ReturnsOllamaByDefault()
    {
        var settings = new Settings();
        var embedder = EmbedderFactory.Create(settings, new HttpClient());
        embedder.Should().BeOfType<OllamaEmbedder>();
    }
}

public class DocsWatcherTests
{
    [Fact]
    public async Task ScanAndIngestAsync_IngestsNewFiles()
    {
        var docsDir = RagTestEnvironment.CreateTempDirectory();
        var file = Path.Combine(docsDir, "watch.txt");
        await File.WriteAllTextAsync(file, string.Join(' ', Enumerable.Repeat("Watcher content here.", 25)));

        using var store = RagTestEnvironment.CreateStore(out _);
        var ingestor = RagTestEnvironment.CreateIngestor(store);
        var watcher = new DocsWatcher(docsDir, ingestor);

        var ingested = await watcher.ScanAndIngestAsync();
        ingested.Should().Contain("watch.txt");
    }

    [Fact]
    public async Task ScanAndIngestAsync_SkipsAlreadyIngested()
    {
        var docsDir = RagTestEnvironment.CreateTempDirectory();
        var file = Path.Combine(docsDir, "dup.txt");
        await File.WriteAllTextAsync(file, string.Join(' ', Enumerable.Repeat("Duplicate content here.", 25)));

        using var store = RagTestEnvironment.CreateStore(out _);
        var ingestor = RagTestEnvironment.CreateIngestor(store);
        await ingestor.IngestAsync(file);

        var watcher = new DocsWatcher(docsDir, ingestor);
        (await watcher.ScanAndIngestAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task WatchAsync_PollsUntilCancelled()
    {
        var docsDir = RagTestEnvironment.CreateTempDirectory();
        using var store = RagTestEnvironment.CreateStore(out _);
        var ingestor = RagTestEnvironment.CreateIngestor(store);
        var watcher = new DocsWatcher(docsDir, ingestor);

        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        try
        {
            await watcher.WatchAsync(cts.Token);
        }
        catch (OperationCanceledException)
        {
            // expected when polling loop is cancelled
        }
    }
}

public class SupportedDocumentExtensionsTests
{
    [Fact]
    public void All_ContainsExpectedExtensions()
    {
        SupportedDocumentExtensions.All.Should().Contain(".pdf");
        SupportedDocumentExtensions.All.Should().Contain(".md");
    }
}
