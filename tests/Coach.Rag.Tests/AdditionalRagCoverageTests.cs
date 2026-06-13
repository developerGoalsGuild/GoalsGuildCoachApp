using Coach.Rag.Chunking;
using Coach.Rag.Embedding;
using Coach.Rag.Watching;
using AppSettings = Coach.Core.Config.Settings;
using Coach.Core.Core;
using Coach.Rag.Ingestion;
using Coach.Rag.Storage;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using FluentAssertions;

namespace Coach.Rag.Tests;

public class SmartChunkerExtendedTests
{
    [Fact]
    public void Chunk_SplitsVeryLongSentence()
    {
        var chunker = new SmartChunker(chunkSizeTokens: 16, overlapTokens: 4);
        var sentence = new string('a', 500);
        var chunks = chunker.Chunk($"{sentence}. Second sentence here.", "long.txt");
        chunks.Count.Should().BeGreaterThan(1);
    }

    [Fact]
    public void TokenHeuristics_SplitsSentences()
    {
        var parts = TokenHeuristics.SplitIntoSentences("First sentence. Second sentence! Third?");
        parts.Count.Should().Be(3);
    }
}

public class DocumentIngestorExtendedTests
{
    [Fact]
    public async Task IngestAsync_ParsesDocxFile()
    {
        using var store = RagTestEnvironment.CreateStore(out _);
        var ingestor = RagTestEnvironment.CreateIngestor(store);
        var file = Path.Combine(RagTestEnvironment.CreateTempDirectory(), "doc.docx");
        CreateDocx(file, "Experience", "Led engineering teams.");

        var result = await ingestor.IngestAsync(file);
        result.Chunks.Should().BeGreaterThan(0);
        DocumentIngestor.ParseDocument(file).Should().Contain("Led engineering");
    }

    [Fact]
    public async Task IngestAsync_ThrowsWhenFileEmpty()
    {
        using var store = RagTestEnvironment.CreateStore(out _);
        var ingestor = RagTestEnvironment.CreateIngestor(store);
        var file = Path.Combine(RagTestEnvironment.CreateTempDirectory(), "empty.txt");
        await File.WriteAllTextAsync(file, "   ");

        await FluentActions.Invoking(() => ingestor.IngestAsync(file)).Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task IngestAsync_ThrowsWhenFileMissing()
    {
        using var store = RagTestEnvironment.CreateStore(out _);
        var ingestor = RagTestEnvironment.CreateIngestor(store);
        await FluentActions.Invoking(() => ingestor.IngestAsync("/no/such/file.txt"))
            .Should().ThrowAsync<FileNotFoundException>();
    }

    private static void CreateDocx(string path, string heading, string body)
    {
        using var doc = WordprocessingDocument.Create(path, WordprocessingDocumentType.Document);
        var main = doc.AddMainDocumentPart();
        main.Document = new Document(new Body());
        var bodyEl = main.Document.Body!;
        bodyEl.Append(new Paragraph(new Run(new Text(heading))));
        bodyEl.Append(new Paragraph(new Run(new Text(body))));
        main.Document.Save();
    }
}

public class EmbedderFactoryExtendedTests
{
    [Fact]
    public void Create_SelectsMlxWhenConfigured()
    {
        var settings = new AppSettings { RagEmbedProvider = "mlx" };
        var embedder = EmbedderFactory.Create(settings, new HttpClient());
        if (Coach.Mlx.MlxPlatform.IsSupported)
            embedder.Should().BeOfType<MlxEmbedder>();
        else
            embedder.Should().BeOfType<OllamaEmbedder>();
    }

    [Fact]
    public async Task MlxEmbedder_UsesFallbackWhenPlatformUnsupported()
    {
        if (Coach.Mlx.MlxPlatform.IsSupported)
            return;

        var embedder = new MlxEmbedder("test-model");
        var vec = await embedder.EmbedAsync("fallback");
        vec.Should().NotBeEmpty();
    }

    [Fact]
    public async Task MlxEmbedder_EmbedsViaBridgeWhenSupported()
    {
        if (!Coach.Mlx.MlxPlatform.IsSupported)
            return;

        var bridge = new Coach.Mlx.Lm.MlxEmbedderBridge(
            "model",
            runner: new LocalFakeMlxRunner { Response = "{\"vectors\":[[0.1,0.2,0.3]]}" });
        var embedder = new MlxEmbedder("model", bridge: bridge);
        var batch = await embedder.EmbedBatchAsync(["hello"]);
        batch.Should().HaveCount(1);
        batch[0].Should().HaveCount(3);
    }
}

internal sealed class LocalFakeMlxRunner : Coach.Mlx.Lm.IMlxProcessRunner
{
    public string Response { get; set; } = "{}";
    public Task<string> RunAsync(string script, string stdinJson, CancellationToken cancellationToken = default) =>
        Task.FromResult(Response);
}

public class DocsWatcherExtendedTests
{
    [Fact]
    public async Task ScanAndIngestAsync_SkipsUnsupportedFiles()
    {
        var docsDir = RagTestEnvironment.CreateTempDirectory();
        await File.WriteAllTextAsync(Path.Combine(docsDir, "skip.exe"), "binary");
        using var store = RagTestEnvironment.CreateStore(out _);
        var watcher = new DocsWatcher(docsDir, RagTestEnvironment.CreateIngestor(store));
        (await watcher.ScanAndIngestAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task ScanAndIngestAsync_ContinuesOnIngestFailure()
    {
        var docsDir = RagTestEnvironment.CreateTempDirectory();
        await File.WriteAllTextAsync(Path.Combine(docsDir, "bad.txt"), "   ");
        await File.WriteAllTextAsync(
            Path.Combine(docsDir, "good.txt"),
            string.Join(' ', Enumerable.Repeat("Valid document content here.", 25)));

        using var store = RagTestEnvironment.CreateStore(out _);
        var watcher = new DocsWatcher(docsDir, RagTestEnvironment.CreateIngestor(store));
        var ingested = await watcher.ScanAndIngestAsync();
        ingested.Should().Contain("good.txt");
    }
}
