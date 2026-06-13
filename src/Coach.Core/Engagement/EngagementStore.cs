using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Coach.Core.Engagement;

public sealed class EngagementStore
{
    private readonly ILogger<EngagementStore> _logger;

    public EngagementStore(ILogger<EngagementStore>? logger = null)
    {
        _logger = logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger<EngagementStore>.Instance;
    }

    public bool SaveManifestActionsAndMetadata(
        string sessionDir,
        IReadOnlyList<Dictionary<string, object?>> actions,
        IReadOnlyDictionary<string, object?>? sessionMetadataUpdates = null)
    {
        var manifestPath = Path.Combine(sessionDir, "manifest.json");
        if (!File.Exists(manifestPath))
        {
            _logger.LogDebug("No manifest at {ManifestPath} — skip persistence", manifestPath);
            return false;
        }

        Dictionary<string, JsonElement> manifest;
        try
        {
            manifest = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(File.ReadAllText(manifestPath))
                       ?? new Dictionary<string, JsonElement>();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not read manifest {ManifestPath}", manifestPath);
            return false;
        }

        var manifestObj = JsonSerializer.Deserialize<Dictionary<string, object?>>(File.ReadAllText(manifestPath))
                          ?? new Dictionary<string, object?>();
        manifestObj["actions"] = actions;

        if (sessionMetadataUpdates is not null)
        {
            var meta = manifestObj.TryGetValue("session_metadata", out var existingMeta) &&
                       existingMeta is Dictionary<string, object?> existingDict
                ? new Dictionary<string, object?>(existingDict)
                : new Dictionary<string, object?>();

            foreach (var (key, value) in sessionMetadataUpdates)
            {
                if (key == "engagement" && value is Dictionary<string, object?> engagementUpdate)
                {
                    var engagement = meta.TryGetValue("engagement", out var existingEngagement) &&
                                     existingEngagement is Dictionary<string, object?> engagementDict
                        ? new Dictionary<string, object?>(engagementDict)
                        : new Dictionary<string, object?>();
                    foreach (var (engKey, engVal) in engagementUpdate)
                        engagement[engKey] = engVal;
                    meta["engagement"] = engagement;
                }
                else
                {
                    meta[key] = value;
                }
            }

            manifestObj["session_metadata"] = meta;
        }

        manifestObj["generated_at"] = DateTimeOffset.UtcNow.ToString("O");

        try
        {
            File.WriteAllText(manifestPath,
                JsonSerializer.Serialize(manifestObj, new JsonSerializerOptions
                {
                    WriteIndented = true,
                    Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
                }));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not write manifest {ManifestPath}", manifestPath);
            return false;
        }

        var tasksPath = Path.Combine(sessionDir, "tasks.json");
        if (File.Exists(tasksPath))
        {
            try
            {
                var tasks = JsonSerializer.Deserialize<Dictionary<string, object?>>(File.ReadAllText(tasksPath))
                            ?? new Dictionary<string, object?>();
                tasks["actions"] = actions;
                tasks["action_count"] = actions.Count;
                tasks["generated_at"] = DateTimeOffset.UtcNow.ToString("O");
                File.WriteAllText(tasksPath,
                    JsonSerializer.Serialize(tasks, new JsonSerializerOptions
                    {
                        WriteIndented = true,
                        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
                    }));
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Could not sync tasks.json");
            }
        }

        return true;
    }
}
