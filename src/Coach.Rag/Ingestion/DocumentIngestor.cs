using Coach.Core.Core;
using Coach.Rag.Chunking;
using Coach.Rag.Embedding;
using Coach.Rag.Storage;
using DocumentFormat.OpenXml.Packaging;
using UglyToad.PdfPig;

namespace Coach.Rag.Ingestion;

public static class SupportedDocumentExtensions
{
    public static readonly HashSet<string> All = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".docx", ".doc", ".txt", ".md",
    };
}

public sealed class DocumentIngestor
{
    private readonly SmartChunker _chunker;
    private readonly IEmbedder _embedder;
    private readonly IVectorStore _store;
    private readonly EventBus? _eventBus;

    public DocumentIngestor(SmartChunker chunker, IEmbedder embedder, IVectorStore store, EventBus? eventBus = null)
    {
        _chunker = chunker;
        _embedder = embedder;
        _store = store;
        _eventBus = eventBus;
    }

    public async Task<IngestResult> IngestAsync(string filePath, CancellationToken cancellationToken = default)
    {
        var path = Path.GetFullPath(filePath);
        var suffix = Path.GetExtension(path);
        if (!SupportedDocumentExtensions.All.Contains(suffix))
            throw new NotSupportedException($"Unsupported file type: {suffix}");

        if (!File.Exists(path))
            throw new FileNotFoundException($"File not found: {path}");

        var text = await Task.Run(() => ParseDocument(path), cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(text))
            throw new InvalidOperationException($"No text content found in {Path.GetFileName(path)}");

        var chunks = _chunker.Chunk(text, Path.GetFileName(path));
        if (chunks.Count == 0)
            throw new InvalidOperationException($"No chunks generated from {Path.GetFileName(path)}");

        var embeddings = await _embedder.EmbedBatchAsync(chunks.Select(c => c.Text).ToList(), cancellationToken)
            .ConfigureAwait(false);
        var docId = Guid.NewGuid().ToString("N")[..12];
        var stored = _store.AddChunks(chunks, embeddings.ToList(), docId, Path.GetFileName(path));

        var result = new IngestResult(docId, Path.GetFileName(path), stored, text.Length);
        if (_eventBus is not null)
            await _eventBus.PublishAsync(EventTopics.DocumentIngested, result, cancellationToken).ConfigureAwait(false);

        return result;
    }

    public async Task<bool> DeleteAsync(string docId, CancellationToken cancellationToken = default)
    {
        var success = _store.DeleteDocument(docId);
        if (success && _eventBus is not null)
            await _eventBus.PublishAsync(EventTopics.DocumentDeleted, new { doc_id = docId }, cancellationToken).ConfigureAwait(false);
        return success;
    }

    public IReadOnlyList<DocumentInfo> ListDocuments() => _store.ListDocuments();

    public static string ExtractText(string path) => ParseDocument(path);

    internal static string ParseDocument(string path)
    {
        var suffix = Path.GetExtension(path).ToLowerInvariant();
        return suffix switch
        {
            ".pdf" => ParsePdf(path),
            ".docx" or ".doc" => ParseDocx(path),
            ".txt" or ".md" => File.ReadAllText(path),
            _ => string.Empty,
        };
    }

    private static string ParsePdf(string path)
    {
        using var document = PdfDocument.Open(path);
        return string.Join("\n\n", document.GetPages().Select(p => p.Text));
    }

    private static string ParseDocx(string path)
    {
        using var doc = WordprocessingDocument.Open(path, false);
        var body = doc.MainDocumentPart?.Document.Body;
        if (body is null)
            return string.Empty;
        return string.Join("\n\n", body.Descendants<DocumentFormat.OpenXml.Wordprocessing.Paragraph>()
            .Select(p => p.InnerText)
            .Where(t => !string.IsNullOrWhiteSpace(t)));
    }
}

public sealed record IngestResult(string DocId, string Filename, int Chunks, int TotalChars);
