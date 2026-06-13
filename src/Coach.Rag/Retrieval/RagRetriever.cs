using Coach.Rag.Embedding;
using Coach.Rag.Storage;

namespace Coach.Rag.Retrieval;

public sealed class RagRetriever
{
    private readonly IEmbedder _embedder;
    private readonly IVectorStore _store;

    public RagRetriever(IEmbedder embedder, IVectorStore store)
    {
        _embedder = embedder;
        _store = store;
    }

    public async Task<IReadOnlyList<VectorSearchResult>> QueryAsync(
        string queryText,
        int nResults = 5,
        double minScore = 0.1,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(queryText) || _store.Count() == 0)
            return [];

        try
        {
            var embedding = await _embedder.EmbedAsync(queryText, cancellationToken).ConfigureAwait(false);
            return _store.Query(embedding, nResults)
                .Where(r => r.Score >= minScore)
                .ToList();
        }
        catch
        {
            return [];
        }
    }

    public string FormatContext(IReadOnlyList<VectorSearchResult> chunks, int maxChars = 3000)
    {
        if (chunks.Count == 0)
            return string.Empty;

        var parts = new List<string>();
        var total = 0;
        foreach (var chunk in chunks)
        {
            var entry = $"[Source: {chunk.Source} | Relevance: {chunk.Score:P0}]\n{chunk.Text}";
            if (total + entry.Length > maxChars)
                break;
            parts.Add(entry);
            total += entry.Length;
        }

        return string.Join("\n\n---\n\n", parts);
    }

    public async Task<string> GetContextForPromptAsync(
        string query,
        int nResults = 5,
        int maxChars = 3000,
        CancellationToken cancellationToken = default)
    {
        var chunks = await QueryAsync(query, nResults, cancellationToken: cancellationToken).ConfigureAwait(false);
        return FormatContext(chunks, maxChars);
    }
}
