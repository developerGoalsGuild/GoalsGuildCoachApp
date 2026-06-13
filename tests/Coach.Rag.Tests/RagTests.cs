using Coach.Rag.Chunking;
using Coach.Rag.Storage;

namespace Coach.Rag.Tests;

public class SmartChunkerTests
{
    [Fact]
    public void Chunk_SplitsIntoMultipleChunks()
    {
        var chunker = new SmartChunker(32, 8);
        var text = string.Join(' ', Enumerable.Repeat("This is a sentence.", 40));
        var chunks = chunker.Chunk(text, "doc.txt");
        Assert.True(chunks.Count > 1);
    }

    [Fact]
    public void Chunk_ReturnsEmpty_ForBlankText()
    {
        var chunker = new SmartChunker();
        Assert.Empty(chunker.Chunk("   "));
    }
}

public class SqliteVectorStoreTests
{
    [Fact]
    public void Query_ReturnsHighestSimilarityFirst()
    {
        var path = Path.Combine(Path.GetTempPath(), $"coach-rag-{Guid.NewGuid():N}.db");
        using var store = new SqliteVectorStore(path);
        store.Initialize();

        var chunks = new List<DocumentChunk>
        {
            new("alpha beta", "a.txt", 0),
            new("gamma delta", "b.txt", 1),
        };
        var embeddings = new List<float[]>
        {
            new float[] { 1, 0, 0 },
            new float[] { 0, 1, 0 },
        };
        store.AddChunks(chunks, embeddings, "doc1", "a.txt");

        var results = store.Query(new float[] { 1, 0, 0 }, 2);
        Assert.Equal(2, results.Count);
        Assert.True(results[0].Score >= results[1].Score);
        Assert.Equal("alpha beta", results[0].Text);
    }

    [Fact]
    public void CosineSimilarity_IsOneForIdenticalVectors()
    {
        var score = SqliteVectorStore.CosineSimilarity(new float[] { 1, 2, 3 }, new float[] { 1, 2, 3 });
        Assert.Equal(1, score, 3);
    }
}

public class HashEmbeddingFallbackTests
{
    [Fact]
    public void Create_IsDeterministic()
    {
        var a = HashEmbeddingFallback.Create("hello", 16);
        var b = HashEmbeddingFallback.Create("hello", 16);
        Assert.Equal(a, b);
    }
}
