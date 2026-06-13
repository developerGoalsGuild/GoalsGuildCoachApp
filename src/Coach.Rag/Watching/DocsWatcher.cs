using Coach.Rag.Ingestion;

namespace Coach.Rag.Watching;

public sealed class DocsWatcher
{
    public const int PollIntervalSeconds = 30;

    private readonly string _docsDirectory;
    private readonly DocumentIngestor _ingestor;

    public DocsWatcher(string docsDirectory, DocumentIngestor ingestor)
    {
        _docsDirectory = docsDirectory;
        _ingestor = ingestor;
    }

    public async Task<IReadOnlyList<string>> ScanAndIngestAsync(CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(_docsDirectory))
            return [];

        var already = _ingestedFilenames();
        var ingested = new List<string>();
        foreach (var path in _candidateFiles())
        {
            if (already.Contains(Path.GetFileName(path)))
                continue;

            try
            {
                await _ingestor.IngestAsync(path, cancellationToken).ConfigureAwait(false);
                ingested.Add(Path.GetFileName(path));
            }
            catch
            {
                // Non-fatal per file.
            }
        }

        return ingested;
    }

    public async Task WatchAsync(CancellationToken cancellationToken = default)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromSeconds(PollIntervalSeconds), cancellationToken).ConfigureAwait(false);
            if (!Directory.Exists(_docsDirectory))
                continue;

            var already = _ingestedFilenames();
            foreach (var path in _candidateFiles())
            {
                if (already.Contains(Path.GetFileName(path)))
                    continue;

                try
                {
                    await _ingestor.IngestAsync(path, cancellationToken).ConfigureAwait(false);
                }
                catch
                {
                    // Keep polling.
                }
            }
        }
    }

    private HashSet<string> _ingestedFilenames() =>
        _ingestor.ListDocuments().Select(d => d.Filename).ToHashSet(StringComparer.OrdinalIgnoreCase);

    private IEnumerable<string> _candidateFiles()
    {
        if (!Directory.Exists(_docsDirectory))
            yield break;

        foreach (var path in Directory.EnumerateFiles(_docsDirectory))
        {
            if (SupportedDocumentExtensions.All.Contains(Path.GetExtension(path)))
                yield return path;
        }
    }
}
