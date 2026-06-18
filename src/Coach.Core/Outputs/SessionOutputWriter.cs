using Coach.Core.Config;
using Microsoft.Extensions.Logging;

namespace Coach.Core.Outputs;

public sealed class SessionOutputWriter
{
    private readonly Settings _settings;
    private readonly ILogger<SessionOutputWriter> _logger;

    public SessionOutputWriter(Settings settings, ILogger<SessionOutputWriter>? logger = null)
    {
        _settings = settings;
        _logger = logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger<SessionOutputWriter>.Instance;
    }

    public async Task WriteAsync(
        string outputDir,
        IReadOnlyDictionary<string, object?> summary,
        IReadOnlyList<Dictionary<string, object?>> actions,
        IReadOnlyDictionary<string, object?> feedback,
        IReadOnlyDictionary<string, object?> sessionMetadata,
        string fullTranscript,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(outputDir))
            return;

        var markdown = new MarkdownWriter();
        var json = new JsonWriter();
        var ical = new ICalWriter();

        var tasks = new List<Task>
        {
            markdown.WriteAsync(outputDir, summary, actions, feedback, fullTranscript, cancellationToken),
            json.WriteAsync(outputDir, actions, summary, feedback, sessionMetadata, cancellationToken),
            ical.WriteAsync(outputDir, actions, sessionMetadata, openInCalendar: false, cancellationToken)
        };

        if (_settings.NotionEnabled && !string.IsNullOrWhiteSpace(_settings.NotionToken))
        {
            var notion = new NotionWriter(_settings.NotionToken);
            tasks.Add(notion.ExportAsync(
                summary: summary,
                actions: actions,
                sessionMetadata: sessionMetadata,
                parentPageId: string.IsNullOrWhiteSpace(_settings.NotionDefaultPageId)
                    ? null
                    : _settings.NotionDefaultPageId,
                databaseId: string.IsNullOrWhiteSpace(_settings.NotionDefaultDatabaseId)
                    ? null
                    : _settings.NotionDefaultDatabaseId,
                cancellationToken: cancellationToken));
        }

        var results = await Task.WhenAll(tasks.Select(WrapTask)).ConfigureAwait(false);
        foreach (var error in results.OfType<Exception>())
            _logger.LogWarning(error, "Output writer error for {OutputDir}", outputDir);

        _logger.LogInformation("Output files written to {OutputDir}", outputDir);
    }

    private static async Task<object?> WrapTask(Task task)
    {
        try
        {
            await task.ConfigureAwait(false);
            return null;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }
}
