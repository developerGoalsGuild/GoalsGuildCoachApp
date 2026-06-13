using System.Text.Json;

namespace Coach.Core.Outputs;

public sealed class JsonWriter
{
    public Task WriteAsync(
        string outputDir,
        IReadOnlyList<Dictionary<string, object?>> actions,
        IReadOnlyDictionary<string, object?> summary,
        IReadOnlyDictionary<string, object?>? feedback = null,
        IReadOnlyDictionary<string, object?>? sessionMetadata = null,
        CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(outputDir);
        return Task.Run(() => Write(outputDir, actions, summary, feedback, sessionMetadata), cancellationToken);
    }

    public static void Write(
        string outputDir,
        IReadOnlyList<Dictionary<string, object?>> actions,
        IReadOnlyDictionary<string, object?> summary,
        IReadOnlyDictionary<string, object?>? feedback,
        IReadOnlyDictionary<string, object?>? sessionMetadata)
    {
        var now = DateTimeOffset.UtcNow.ToString("O");
        var tasksPayload = new Dictionary<string, object?>
        {
            ["generated_at"] = now,
            ["meeting_type"] = summary.TryGetValue("meeting_type", out var meetingType) ? meetingType : "unknown",
            ["action_count"] = actions.Count,
            ["actions"] = actions
        };

        var tasksPath = Path.Combine(outputDir, "tasks.json");
        File.WriteAllText(tasksPath, Serialize(tasksPayload));

        var manifestPath = Path.Combine(outputDir, "manifest.json");
        var existingName = "";
        Dictionary<string, object?>? existingLiveTips = null;

        if (File.Exists(manifestPath))
        {
            try
            {
                var existing = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(File.ReadAllText(manifestPath));
                if (existing is not null)
                {
                    if (existing.TryGetValue("name", out var nameEl))
                        existingName = nameEl.GetString() ?? "";
                    if (existing.TryGetValue("session_metadata", out var metaEl) &&
                        metaEl.ValueKind == JsonValueKind.Object &&
                        metaEl.TryGetProperty("live_tips", out var tipsEl))
                    {
                        existingLiveTips = new Dictionary<string, object?>
                        {
                            ["live_tips"] = JsonSerializer.Deserialize<object>(tipsEl.GetRawText())
                        };
                    }
                }
            }
            catch
            {
            }
        }

        var meta = sessionMetadata is not null
            ? new Dictionary<string, object?>(sessionMetadata)
            : new Dictionary<string, object?>();

        var name = meta.TryGetValue("name", out var metaName) && metaName is not null
            ? metaName.ToString()
            : existingName;

        if (!meta.ContainsKey("live_tips") && existingLiveTips is not null &&
            existingLiveTips.TryGetValue("live_tips", out var preservedTips))
            meta["live_tips"] = preservedTips;

        var manifest = new Dictionary<string, object?>
        {
            ["generated_at"] = now,
            ["name"] = name ?? "",
            ["session_metadata"] = meta,
            ["summary"] = summary,
            ["actions"] = actions,
            ["feedback"] = feedback ?? new Dictionary<string, object?>()
        };

        File.WriteAllText(manifestPath, Serialize(manifest));
    }

    private static string Serialize(object payload) =>
        JsonSerializer.Serialize(payload, new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        });
}
