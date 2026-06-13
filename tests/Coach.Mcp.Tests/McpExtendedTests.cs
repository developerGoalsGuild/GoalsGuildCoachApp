using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coach.Core.Config;
using Coach.Mcp.Servers;
using Coach.Rag.Chunking;
using Coach.Rag.Embedding;
using Coach.Rag.Ingestion;
using Coach.Rag.Retrieval;
using Coach.Rag.Storage;
using Coach.Transcription;
using FluentAssertions;
using Microsoft.Extensions.Hosting;

namespace Coach.Mcp.Tests;

internal static class McpTestEnvironment
{
    public static string CreateTempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"coach-mcp-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }
}

internal sealed class FakeEmbedder : IEmbedder
{
    public int EmbeddingDim => 8;
    public Task<float[]> EmbedAsync(string text, CancellationToken cancellationToken = default) =>
        Task.FromResult(HashEmbeddingFallback.Create(text, EmbeddingDim));
    public Task<IReadOnlyList<float[]>> EmbedBatchAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<float[]>>(texts.Select(t => HashEmbeddingFallback.Create(t, EmbeddingDim)).ToList());
}

internal sealed class RagTestStack
{
    public RagStack Stack { get; }

    public RagTestStack()
    {
        var dir = McpTestEnvironment.CreateTempDirectory();
        var dbPath = Path.Combine(dir, "vectors.db");
        var store = new SqliteVectorStore(dbPath);
        store.Initialize();
        var ingestor = new DocumentIngestor(new SmartChunker(64, 16), new FakeEmbedder(), store);
        var retriever = new RagRetriever(new FakeEmbedder(), store);
        Stack = new RagStack { Ingestor = ingestor, Retriever = retriever };
        RagTools.Configure(Stack);
    }
}

[Collection("McpRagTools")]
public class RagToolsTests
{
    [Fact]
    public async Task SearchKnowledgeBase_ReturnsFormattedContext()
    {
        var dir = McpTestEnvironment.CreateTempDirectory();
        var store = new SqliteVectorStore(Path.Combine(dir, "vectors.db"));
        store.Initialize();
        var text = "Knowledge base chunk for MCP search tool coverage.";
        store.AddChunks(
            [new DocumentChunk(text, "kb.txt", 0)],
            [HashEmbeddingFallback.Create(text, 8)],
            "doc1",
            "kb.txt");

        var embedder = new FakeEmbedder();
        var stack = new RagStack
        {
            Ingestor = new DocumentIngestor(new SmartChunker(64, 16), embedder, store),
            Retriever = new RagRetriever(embedder, store)
        };
        RagTools.Configure(stack);

        var result = await RagTools.SearchKnowledgeBase(text, 5);
        result.Should().NotBeNull();
        RagTools.ListDocuments().Should().Contain("\"Filename\":\"kb.txt\"");
    }

    [Fact]
    public async Task IngestDocument_ReturnsJsonResult()
    {
        var stack = new RagTestStack();
        var file = Path.Combine(McpTestEnvironment.CreateTempDirectory(), "ingest.txt");
        await File.WriteAllTextAsync(file, string.Join(' ', Enumerable.Repeat("Ingest via MCP tool.", 25)));

        var json = await RagTools.IngestDocument(file);
        json.Should().Contain("DocId");
    }

    [Fact]
    public async Task ListAndDeleteDocument_Work()
    {
        var stack = new RagTestStack();
        var file = Path.Combine(McpTestEnvironment.CreateTempDirectory(), "list.txt");
        await File.WriteAllTextAsync(file, string.Join(' ', Enumerable.Repeat("List and delete test.", 25)));
        var ingested = await stack.Stack.Ingestor.IngestAsync(file);

        RagTools.ListDocuments().Should().Contain(ingested.DocId);
        (await RagTools.DeleteDocument(ingested.DocId)).Should().Be("Deleted: true");
    }
}

[Collection("LiveTranscript")]
public class TranscriptionToolsExtendedTests
{
    [Fact]
    public void GetFullTranscript_ReturnsAllSegments()
    {
        LiveTranscriptStore.ResetForTesting();
        LiveTranscriptStore.Append(new LiveTranscriptEntry("Part one", 0));
        LiveTranscriptStore.Append(new LiveTranscriptEntry("Part two", 5));
        TranscriptionTools.GetFullTranscript().Should().Contain("Part two");
    }

    [Fact]
    public void ListSessions_ReturnsFolders()
    {
        var dir = McpTestEnvironment.CreateTempDirectory();
        var sessionDir = Path.Combine(dir, "2026-06-12_test");
        Directory.CreateDirectory(sessionDir);
        File.WriteAllText(Path.Combine(sessionDir, "transcript.txt"), "hello");

        var json = TranscriptionTools.ListSessions(dir);
        json.Should().Contain("2026-06-12_test");
    }

    [Fact]
    public void GetSessionTranscript_ReadsFile()
    {
        var dir = McpTestEnvironment.CreateTempDirectory();
        var sessionDir = Path.Combine(dir, "session1");
        Directory.CreateDirectory(sessionDir);
        File.WriteAllText(Path.Combine(sessionDir, "transcript.txt"), "stored transcript");

        TranscriptionTools.GetSessionTranscript("session1", dir).Should().Be("stored transcript");
        TranscriptionTools.GetSessionTranscript("missing", dir).Should().Contain("not found");
    }
}

public class NotionToolsExtendedTests
{
    [Fact]
    public async Task ExportSummaryToNotion_ReturnsErrorWhenFileMissing()
    {
        var result = await NotionTools.ExportSummaryToNotion("/no/such/file.txt", "page-id", notionToken: "token");
        result.Should().Contain("File not found");
    }

    [Fact]
    public async Task ExportSummaryToNotion_ReturnsErrorWithoutToken()
    {
        var file = Path.Combine(McpTestEnvironment.CreateTempDirectory(), "summary.txt");
        await File.WriteAllTextAsync(file, "summary body");
        Environment.SetEnvironmentVariable("NOTION_TOKEN", null);
        var result = await NotionTools.ExportSummaryToNotion(file, "page-id");
        result.Should().Contain("NOTION_TOKEN");
    }

    [Fact]
    public async Task GetNotionDatabases_ReturnsApiResponseWithToken()
    {
        Environment.SetEnvironmentVariable("NOTION_TOKEN", "secret_test");
        var result = await NotionTools.GetNotionDatabases();
        result.Should().NotBeNullOrWhiteSpace();
    }
}

[Collection("McpRagTools")]
public class McpServerHostTests
{
    [Fact]
    public void BuildTranscriptionServer_ReturnsHost()
    {
        using var host = McpServerHost.BuildTranscriptionServer();
        host.Should().BeAssignableTo<IHost>();
    }

    [Fact]
    public void BuildCalendarServer_ReturnsHost()
    {
        using var host = McpServerHost.BuildCalendarServer();
        host.Should().BeAssignableTo<IHost>();
    }

    [Fact]
    public void BuildNotionServer_ReturnsHost()
    {
        using var host = McpServerHost.BuildNotionServer();
        host.Should().BeAssignableTo<IHost>();
    }

    [Fact]
    public void BuildRagServer_ConfiguresStack()
    {
        var dir = McpTestEnvironment.CreateTempDirectory();
        var settings = new Settings
        {
            DataDir = dir,
            ChromaDbDir = Path.Combine(dir, "chroma"),
            DocsDir = Path.Combine(dir, "docs")
        };
        using var host = McpServerHost.BuildRagServer(settings, new HttpClient());
        host.Should().BeAssignableTo<IHost>();
        FluentActions.Invoking(() => RagTools.ListDocuments()).Should().NotThrow();
    }
}

[Collection("McpRagTools")]
public class RagStackTests
{
    [Fact]
    public void Create_WiresIngestorAndRetriever()
    {
        var dir = McpTestEnvironment.CreateTempDirectory();
        var settings = new Settings
        {
            DataDir = dir,
            ChromaDbDir = Path.Combine(dir, "chroma"),
            DocsDir = Path.Combine(dir, "docs")
        };
        var stack = RagStack.Create(settings, new HttpClient(new HttpMessageHandlerStub()));
        stack.Ingestor.Should().NotBeNull();
        stack.Retriever.Should().NotBeNull();
    }
}

internal sealed class HttpMessageHandlerStub : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new { embedding = new float[] { 1f, 0f } })
        });
}
