using Coach.Rag.Chunking;
using Coach.Rag.Storage;
using Coach.Rag.Watching;
using FluentAssertions;

namespace Coach.Rag.Tests;

public class ThresholdCoverageTests
{
    [Fact]
    public void VectorSearchResult_StoresAllFields()
    {
        var result = new VectorSearchResult("text", "source.txt", "doc-1", 2, 0.95);
        result.Text.Should().Be("text");
        result.Source.Should().Be("source.txt");
        result.DocId.Should().Be("doc-1");
        result.ChunkIndex.Should().Be(2);
        result.Score.Should().Be(0.95);
    }

    [Fact]
    public async Task DocsWatcher_ScanAndIngestAsync_ReturnsEmptyWhenDirectoryMissing()
    {
        using var store = RagTestEnvironment.CreateStore(out _);
        var watcher = new DocsWatcher(
            Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}"),
            RagTestEnvironment.CreateIngestor(store));
        (await watcher.ScanAndIngestAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task DocsWatcher_WatchAsync_SkipsWhenDirectoryRemoved()
    {
        var docsDir = RagTestEnvironment.CreateTempDirectory();
        using var store = RagTestEnvironment.CreateStore(out _);
        var watcher = new DocsWatcher(docsDir, RagTestEnvironment.CreateIngestor(store));

        Directory.Delete(docsDir, recursive: true);
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        try
        {
            await watcher.WatchAsync(cts.Token);
        }
        catch (OperationCanceledException)
        {
        }
    }

    [Fact]
    public void TokenHeuristics_CountTokensApprox_EstimatesLength()
    {
        TokenHeuristics.CountTokensApprox("12345678").Should().Be(2);
        TokenHeuristics.SplitIntoSentences("   ").Should().BeEmpty();
    }

    [Fact]
    public void SqliteVectorStore_Query_WithDocFilter_ReturnsMatchingDocument()
    {
        var path = Path.Combine(Path.GetTempPath(), $"coach-rag-{Guid.NewGuid():N}.db");
        using var store = new SqliteVectorStore(path);
        store.Initialize();

        store.AddChunks(
            [new DocumentChunk("alpha", "a.txt", 0), new DocumentChunk("beta", "b.txt", 0)],
            [new float[] { 1, 0 }, new float[] { 0, 1 }],
            "doc-a",
            "a.txt");
        store.AddChunks(
            [new DocumentChunk("gamma", "c.txt", 0)],
            [new float[] { 0, 1 }],
            "doc-b",
            "c.txt");

        var filtered = store.Query(new float[] { 0, 1 }, nResults: 5, docIdFilter: "doc-b");
        filtered.Should().ContainSingle(r => r.DocId == "doc-b");
    }
}
