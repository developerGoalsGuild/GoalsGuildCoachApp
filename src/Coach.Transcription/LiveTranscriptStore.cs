namespace Coach.Transcription;

public sealed record LiveTranscriptEntry(string Text, double StartTs);

public static class LiveTranscriptStore
{
    private static readonly List<LiveTranscriptEntry> Segments = [];
    private static readonly object Gate = new();

    public static void SetSegments(IEnumerable<LiveTranscriptEntry> segments)
    {
        lock (Gate)
        {
            Segments.Clear();
            Segments.AddRange(segments);
        }
    }

    public static void Append(LiveTranscriptEntry segment)
    {
        lock (Gate)
        {
            Segments.Add(segment);
        }
    }

    public static IReadOnlyList<LiveTranscriptEntry> Snapshot()
    {
        lock (Gate)
        {
            return Segments.ToList();
        }
    }

    public static string GetLiveText(int seconds)
    {
        var take = Math.Max(1, seconds / 5);
        lock (Gate)
        {
            return string.Join('\n', Segments.TakeLast(take).Select(s => s.Text));
        }
    }

    public static string GetFullText()
    {
        lock (Gate)
        {
            return string.Join('\n', Segments.Select(s => s.Text));
        }
    }

    public static IReadOnlyList<LiveTranscriptEntry> Search(string query)
    {
        var q = query.ToLowerInvariant();
        lock (Gate)
        {
            return Segments.Where(s => s.Text.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        }
    }

    public static void ResetForTesting()
    {
        lock (Gate)
        {
            Segments.Clear();
        }
    }
}

public static class SessionTranscriptPaths
{
    public static string ResolveSessionsDirectory(string? overridePath = null)
    {
        if (!string.IsNullOrWhiteSpace(overridePath))
            return overridePath;

        return Path.Combine(Coach.Core.Config.SettingsProvider.AppSupportDir, "sessions");
    }

    public static IReadOnlyList<string> ListSessionFolders(string sessionsDir)
    {
        if (!Directory.Exists(sessionsDir))
            return Array.Empty<string>();
        return Directory.GetDirectories(sessionsDir).Select(Path.GetFileName).Where(n => n is not null).Cast<string>().OrderBy(n => n).ToList();
    }

    public static string? ReadSessionTranscript(string sessionsDir, string sessionFolder)
    {
        var file = Path.Combine(sessionsDir, sessionFolder, "transcript.txt");
        return File.Exists(file) ? File.ReadAllText(file) : null;
    }
}
