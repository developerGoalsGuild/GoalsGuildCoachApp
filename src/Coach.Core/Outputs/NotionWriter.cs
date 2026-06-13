using System.Globalization;

namespace Coach.Core.Outputs;

public interface INotionClient
{
    Task<NotionPageResult> CreatePageAsync(
        string parentPageId,
        string title,
        IReadOnlyList<Dictionary<string, object?>> blocks,
        CancellationToken cancellationToken = default);

    Task<NotionDatabaseResult> RetrieveDatabaseAsync(string databaseId, CancellationToken cancellationToken = default);

    Task<NotionPageResult> CreateDatabasePageAsync(
        string databaseId,
        IReadOnlyDictionary<string, object?> properties,
        CancellationToken cancellationToken = default);
}

public sealed record NotionPageResult(string Url, string Id);
public sealed record NotionDatabaseResult(IReadOnlyDictionary<string, NotionPropertyInfo> Properties);

public sealed record NotionPropertyInfo(string Name, string Type, IReadOnlyList<string> OptionNames);

public sealed class NotionExportResult
{
    public string? SummaryPage { get; set; }
    public int ActionsCreated { get; set; }
    public int ActionsSkipped { get; set; }
    public List<string> SkipReasons { get; } = new();
}

public sealed class NotionWriter
{
    private readonly string _token;
    private readonly INotionClient? _client;

    public NotionWriter(string token, INotionClient? client = null)
    {
        _token = token;
        _client = client;
    }

    public async Task<NotionExportResult> ExportAsync(
        string? outputDir = null,
        IReadOnlyDictionary<string, object?>? summary = null,
        IReadOnlyList<Dictionary<string, object?>>? actions = null,
        IReadOnlyDictionary<string, object?>? sessionMetadata = null,
        string? parentPageId = null,
        string? databaseId = null,
        CancellationToken cancellationToken = default)
    {
        _ = outputDir;
        if (string.IsNullOrWhiteSpace(_token))
        {
            return new NotionExportResult();
        }

        summary ??= new Dictionary<string, object?>();
        actions ??= Array.Empty<Dictionary<string, object?>>();
        sessionMetadata ??= new Dictionary<string, object?>();
        var results = new NotionExportResult();

        if (!string.IsNullOrWhiteSpace(parentPageId))
        {
            try
            {
                var client = RequireClient();
                var url = await ExportSummaryPageAsync(client, summary, actions, sessionMetadata, parentPageId,
                    cancellationToken).ConfigureAwait(false);
                results.SummaryPage = url;
            }
            catch (Exception ex)
            {
                results.SkipReasons.Add($"Summary page failed: {ex.Message}");
            }
        }

        if (!string.IsNullOrWhiteSpace(databaseId) && actions.Count > 0)
        {
            try
            {
                var client = RequireClient();
                var (created, skipped, reasons) = await ExportActionsToDatabaseAsync(
                    client, actions, sessionMetadata, databaseId, cancellationToken).ConfigureAwait(false);
                results.ActionsCreated = created;
                results.ActionsSkipped = skipped;
                results.SkipReasons.AddRange(reasons);
            }
            catch (Exception ex)
            {
                results.SkipReasons.Add($"Actions export failed: {ex.Message}");
            }
        }

        return results;
    }

    private INotionClient RequireClient()
        => _client ?? throw new InvalidOperationException("Notion client is not configured.");

    private static async Task<string> ExportSummaryPageAsync(
        INotionClient notion,
        IReadOnlyDictionary<string, object?> summary,
        IReadOnlyList<Dictionary<string, object?>> actions,
        IReadOnlyDictionary<string, object?> metadata,
        string parentPageId,
        CancellationToken cancellationToken)
    {
        var source = metadata.TryGetValue("source", out var sourceObj) ? sourceObj?.ToString() ?? "meeting" : "meeting";
        var dateStr = metadata.TryGetValue("started_at", out var startedObj)
            ? startedObj?.ToString()?[..Math.Min(10, startedObj.ToString()?.Length ?? 0)] ?? ""
            : "";
        var title = $"Meeting Summary - {CultureInfo.InvariantCulture.TextInfo.ToTitleCase(source)} - {dateStr}";
        var blocks = new List<Dictionary<string, object?>>();

        if (summary.TryGetValue("executive_summary", out var executiveSummary) && executiveSummary is not null)
        {
            blocks.Add(HeadingBlock("Summary"));
            blocks.Add(ParagraphBlock(executiveSummary.ToString()!));
        }

        if (summary.TryGetValue("key_points", out var keyPoints) && keyPoints is IEnumerable<object> points)
        {
            blocks.Add(HeadingBlock("Key Points"));
            blocks.AddRange(points.Select(p => BulletBlock(p.ToString()!)));
        }

        if (actions.Count > 0)
        {
            blocks.Add(HeadingBlock("Action Items"));
            blocks.AddRange(actions.Select(action =>
            {
                var due = action.TryGetValue("due_date", out var dueObj) && dueObj is not null
                    ? $" (due: {dueObj})"
                    : "";
                return TodoBlock($"{GetString(action, "title")}{due}");
            }));
        }

        var response = await notion.CreatePageAsync(parentPageId, title, blocks.Take(100).ToList(), cancellationToken)
            .ConfigureAwait(false);
        return response.Url;
    }

    private static async Task<(int Created, int Skipped, List<string> Reasons)> ExportActionsToDatabaseAsync(
        INotionClient notion,
        IReadOnlyList<Dictionary<string, object?>> actions,
        IReadOnlyDictionary<string, object?> metadata,
        string databaseId,
        CancellationToken cancellationToken)
    {
        _ = metadata;
        var database = await notion.RetrieveDatabaseAsync(databaseId, cancellationToken).ConfigureAwait(false);
        var titleProp = FindTitleProperty(database.Properties);
        var hasStatus = database.Properties.TryGetValue("Status", out var statusProp) &&
                        statusProp.Type is "status" or "select";
        var hasPriority = database.Properties.TryGetValue("Priority", out var priorityProp) &&
                          priorityProp.Type == "select";
        var statusName = ResolveStatusName(database.Properties);

        var created = 0;
        var skipped = 0;
        var reasons = new List<string>();

        foreach (var action in actions)
        {
            try
            {
                var properties = new Dictionary<string, object?>
                {
                    [titleProp] = GetString(action, "title")
                };

                if (hasStatus)
                    properties["Status"] = statusName;
                if (hasPriority && action.TryGetValue("priority", out var priority) && priority is not null)
                    properties["Priority"] = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(priority.ToString()!.ToLowerInvariant());

                await notion.CreateDatabasePageAsync(databaseId, properties, cancellationToken).ConfigureAwait(false);
                created++;
            }
            catch (Exception ex)
            {
                skipped++;
                reasons.Add($"'{GetString(action, "title", "?")}': {ex.Message}");
            }
        }

        return (created, skipped, reasons);
    }

    public static string FindTitleProperty(IReadOnlyDictionary<string, NotionPropertyInfo> properties)
    {
        foreach (var property in properties.Values)
        {
            if (property.Type == "title")
                return property.Name;
        }

        return "Name";
    }

    public static string ResolveStatusName(IReadOnlyDictionary<string, NotionPropertyInfo> properties)
    {
        if (!properties.TryGetValue("Status", out var status))
            return "Not Started";

        if (status.Type == "status")
        {
            if (status.OptionNames.Contains("Not started"))
                return "Not started";
            if (status.OptionNames.Contains("Not Started"))
                return "Not Started";
            return status.OptionNames.FirstOrDefault() ?? "Not started";
        }

        if (status.Type == "select")
            return status.OptionNames.FirstOrDefault() ?? "Not Started";

        return "Not Started";
    }

    private static Dictionary<string, object?> HeadingBlock(string text) => new()
    {
        ["object"] = "block",
        ["type"] = "heading_2",
        ["heading_2"] = new Dictionary<string, object?>
        {
            ["rich_text"] = new[] { TextChunk(text) }
        }
    };

    private static Dictionary<string, object?> ParagraphBlock(string text) => new()
    {
        ["object"] = "block",
        ["type"] = "paragraph",
        ["paragraph"] = new Dictionary<string, object?>
        {
            ["rich_text"] = new[] { TextChunk(text) }
        }
    };

    private static Dictionary<string, object?> BulletBlock(string text) => new()
    {
        ["object"] = "block",
        ["type"] = "bulleted_list_item",
        ["bulleted_list_item"] = new Dictionary<string, object?>
        {
            ["rich_text"] = new[] { TextChunk(text) }
        }
    };

    private static Dictionary<string, object?> TodoBlock(string text) => new()
    {
        ["object"] = "block",
        ["type"] = "to_do",
        ["to_do"] = new Dictionary<string, object?>
        {
            ["rich_text"] = new[] { TextChunk(text) },
            ["checked"] = false
        }
    };

    private static Dictionary<string, object?> TextChunk(string text) => new()
    {
        ["type"] = "text",
        ["text"] = new Dictionary<string, object?> { ["content"] = text }
    };

    private static string GetString(IReadOnlyDictionary<string, object?> dict, string key, string defaultValue = "")
        => dict.TryGetValue(key, out var value) && value is not null ? value.ToString() ?? defaultValue : defaultValue;
}
