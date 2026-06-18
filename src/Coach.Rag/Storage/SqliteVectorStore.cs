using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Coach.Rag.Chunking;

namespace Coach.Rag.Storage;

public sealed record VectorSearchResult(
    string Text,
    string Source,
    string DocId,
    int ChunkIndex,
    double Score);

public interface IVectorStore
{
    void Initialize();
    int AddChunks(IReadOnlyList<DocumentChunk> chunks, IReadOnlyList<float[]> embeddings, string docId, string filename);
    IReadOnlyList<VectorSearchResult> Query(float[] queryEmbedding, int nResults = 5, string? docIdFilter = null);
    bool DeleteDocument(string docId);
    IReadOnlyList<DocumentInfo> ListDocuments();
    int CountChunksForDocument(string docId);
    int Count();
}

public sealed record DocumentInfo(string DocId, string Filename, int ChunkCount = 0);

public sealed class SqliteVectorStore : IVectorStore, IDisposable
{
    private readonly string _connectionString;
    private Microsoft.Data.Sqlite.SqliteConnection? _connection;

    public SqliteVectorStore(string databasePath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(databasePath) ?? ".");
        _connectionString = $"Data Source={databasePath}";
    }

    public void Initialize()
    {
        _connection = new Microsoft.Data.Sqlite.SqliteConnection(_connectionString);
        _connection.Open();

        using var cmd = _connection.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS chunks (
                id TEXT PRIMARY KEY,
                doc_id TEXT NOT NULL,
                source TEXT NOT NULL,
                chunk_index INTEGER NOT NULL,
                text TEXT NOT NULL,
                embedding BLOB NOT NULL
            );
            CREATE INDEX IF NOT EXISTS idx_chunks_doc_id ON chunks(doc_id);
            """;
        cmd.ExecuteNonQuery();
    }

    public int AddChunks(IReadOnlyList<DocumentChunk> chunks, IReadOnlyList<float[]> embeddings, string docId, string filename)
    {
        EnsureOpen();
        var added = 0;
        using var tx = _connection!.BeginTransaction();
        for (var i = 0; i < chunks.Count; i++)
        {
            using var cmd = _connection.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT OR REPLACE INTO chunks(id, doc_id, source, chunk_index, text, embedding)
                VALUES ($id, $doc_id, $source, $chunk_index, $text, $embedding)
                """;
            var chunk = chunks[i];
            cmd.Parameters.AddWithValue("$id", $"{docId}_chunk_{chunk.ChunkIndex}");
            cmd.Parameters.AddWithValue("$doc_id", docId);
            cmd.Parameters.AddWithValue("$source", filename);
            cmd.Parameters.AddWithValue("$chunk_index", chunk.ChunkIndex);
            cmd.Parameters.AddWithValue("$text", chunk.Text);
            cmd.Parameters.AddWithValue("$embedding", FloatsToBlob(embeddings[i]));
            added += cmd.ExecuteNonQuery();
        }

        tx.Commit();
        return added;
    }

    public IReadOnlyList<VectorSearchResult> Query(float[] queryEmbedding, int nResults = 5, string? docIdFilter = null)
    {
        EnsureOpen();
        var results = new List<VectorSearchResult>();
        using var cmd = _connection!.CreateCommand();
        cmd.CommandText = docIdFilter is null
            ? "SELECT doc_id, source, chunk_index, text, embedding FROM chunks"
            : "SELECT doc_id, source, chunk_index, text, embedding FROM chunks WHERE doc_id = $doc_id";
        if (docIdFilter is not null)
            cmd.Parameters.AddWithValue("$doc_id", docIdFilter);

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var embedding = BlobToFloats((byte[])reader["embedding"]);
            var score = CosineSimilarity(queryEmbedding, embedding);
            results.Add(new VectorSearchResult(
                reader.GetString(3),
                reader.GetString(1),
                reader.GetString(0),
                reader.GetInt32(2),
                score));
        }

        return results
            .OrderByDescending(r => r.Score)
            .Take(Math.Min(nResults, Count()))
            .ToList();
    }

    public bool DeleteDocument(string docId)
    {
        EnsureOpen();
        using var cmd = _connection!.CreateCommand();
        cmd.CommandText = "DELETE FROM chunks WHERE doc_id = $doc_id";
        cmd.Parameters.AddWithValue("$doc_id", docId);
        return cmd.ExecuteNonQuery() > 0;
    }

    public IReadOnlyList<DocumentInfo> ListDocuments()
    {
        EnsureOpen();
        var docs = new Dictionary<string, DocumentInfo>(StringComparer.Ordinal);
        using var cmd = _connection!.CreateCommand();
        cmd.CommandText = """
            SELECT doc_id, source, COUNT(*) AS chunk_count
            FROM chunks
            GROUP BY doc_id, source
            """;
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var docId = reader.GetString(0);
            docs[docId] = new DocumentInfo(docId, reader.GetString(1), reader.GetInt32(2));
        }

        return docs.Values.ToList();
    }

    public int CountChunksForDocument(string docId)
    {
        EnsureOpen();
        using var cmd = _connection!.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM chunks WHERE doc_id = $doc_id";
        cmd.Parameters.AddWithValue("$doc_id", docId);
        return Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    public int Count()
    {
        EnsureOpen();
        using var cmd = _connection!.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM chunks";
        return Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    public void Dispose()
    {
        _connection?.Dispose();
        _connection = null;
    }

    private void EnsureOpen()
    {
        if (_connection is null)
            Initialize();
    }

    internal static byte[] FloatsToBlob(float[] values)
    {
        var bytes = new byte[values.Length * sizeof(float)];
        Buffer.BlockCopy(values, 0, bytes, 0, bytes.Length);
        return bytes;
    }

    internal static float[] BlobToFloats(byte[] blob)
    {
        var values = new float[blob.Length / sizeof(float)];
        Buffer.BlockCopy(blob, 0, values, 0, blob.Length);
        return values;
    }

    public static double CosineSimilarity(float[] a, float[] b)
    {
        if (a.Length == 0 || b.Length == 0 || a.Length != b.Length)
            return 0;

        double dot = 0, na = 0, nb = 0;
        for (var i = 0; i < a.Length; i++)
        {
            dot += a[i] * b[i];
            na += a[i] * a[i];
            nb += b[i] * b[i];
        }

        var denom = Math.Sqrt(na) * Math.Sqrt(nb);
        return denom <= 0 ? 0 : dot / denom;
    }
}

public static class HashEmbeddingFallback
{
    public static float[] Create(string text, int dim = 768)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(text));
        var repeated = new byte[dim * sizeof(float)];
        for (var i = 0; i < repeated.Length; i++)
            repeated[i] = hash[i % hash.Length];

        var floats = new float[dim];
        Buffer.BlockCopy(repeated, 0, floats, 0, repeated.Length);
        var norm = Math.Sqrt(floats.Sum(v => v * v));
        if (norm <= 0)
            return floats;

        for (var i = 0; i < floats.Length; i++)
            floats[i] = (float)(floats[i] / norm);
        return floats;
    }
}
