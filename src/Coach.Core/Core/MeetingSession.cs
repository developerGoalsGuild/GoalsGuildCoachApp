using System.Text.RegularExpressions;

namespace Coach.Core.Core;

public enum SessionState
{
    Idle,
    Detecting,
    Active,
    Ending,
    Review
}

public enum CallSource
{
    Teams,
    WhatsApp,
    Meet,
    Manual,
    Unknown
}

public sealed class TranscriptSegment
{
    public string Text { get; set; } = "";
    public double StartTs { get; set; }
    public double EndTs { get; set; }
    public string Language { get; set; } = "en";
    public double Confidence { get; set; } = 1.0;
    public string Speaker { get; set; } = "other";

    public string Formatted()
    {
        var mins = (int)(StartTs / 60);
        var secs = (int)(StartTs % 60);
        var speakerTag = string.Equals(Speaker, "me", StringComparison.OrdinalIgnoreCase) ? "Me" : "Other";
        return $"[{mins:00}:{secs:00}] [{speakerTag}] {Text}";
    }
}

public interface ILicenseGuard
{
    void AssertLicensed();
}

public sealed class NullLicenseGuard : ILicenseGuard
{
    public void AssertLicensed()
    {
    }
}

public sealed class MeetingSession
{
    private static readonly Regex SlugRegex = new(@"[^A-Za-z0-9]+", RegexOptions.Compiled);

    public string Id { get; } = Guid.NewGuid().ToString("N")[..8];
    public CallSource Source { get; private set; } = CallSource.Unknown;
    public DateTimeOffset StartedAt { get; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? EndedAt { get; private set; }
    public SessionState State { get; private set; } = SessionState.Idle;
    public List<TranscriptSegment> Segments { get; } = new();
    public string DetectedLanguage { get; private set; } = "en";
    public string? OutputDir { get; private set; }
    public string Title { get; private set; } = "";

    public void Start(CallSource source, string sessionsDir, string title = "",
        ILicenseGuard? licenseGuard = null)
    {
        (licenseGuard ?? new NullLicenseGuard()).AssertLicensed();
        Source = source;
        Title = string.Join(' ', (title ?? "").Split(Array.Empty<char>(), StringSplitOptions.RemoveEmptyEntries)).Trim();
        State = SessionState.Active;

        var ts = StartedAt.UtcDateTime.ToString("yyyy-MM-dd_HH-mm");
        var slug = SlugifyTitle(Title);
        var suffix = string.IsNullOrEmpty(slug) ? source.ToString().ToLowerInvariant() : $"{source.ToString().ToLowerInvariant()}_{slug}";
        OutputDir = Path.Combine(sessionsDir, $"{ts}_{suffix}");
        Directory.CreateDirectory(OutputDir);
    }

    public void End()
    {
        EndedAt = DateTimeOffset.UtcNow;
        State = SessionState.Review;
    }

    public void AddSegment(TranscriptSegment segment)
    {
        Segments.Add(segment);
        if (!string.IsNullOrWhiteSpace(segment.Language) && segment.Language != "en")
            DetectedLanguage = segment.Language;
    }

    public void SwapSpeakers()
    {
        foreach (var segment in Segments)
        {
            var speaker = (segment.Speaker ?? "").ToLowerInvariant();
            segment.Speaker = speaker switch
            {
                "me" => "other",
                "other" => "me",
                _ => segment.Speaker ?? "other"
            };
        }
    }

    public string FullTranscript => string.Join(Environment.NewLine, Segments.Select(s => s.Formatted()));

    public void PersistTranscriptSnapshot()
    {
        if (string.IsNullOrWhiteSpace(OutputDir))
            return;

        try
        {
            Outputs.MarkdownWriter.WriteTranscript(OutputDir, FullTranscript);
        }
        catch
        {
        }
    }

    public string RecentTranscript => GetRecentText(60.0);

    public double DurationSeconds
    {
        get
        {
            var end = EndedAt ?? DateTimeOffset.UtcNow;
            return (end - StartedAt).TotalSeconds;
        }
    }

    public double DurationMinutes => Math.Round(DurationSeconds / 60.0, 1);

    public Dictionary<string, object?> Metadata() => new()
    {
        ["id"] = Id,
        ["source"] = Source.ToString().ToLowerInvariant(),
        ["name"] = Title,
        ["started_at"] = StartedAt.UtcDateTime.ToString("O"),
        ["duration_minutes"] = DurationMinutes,
        ["language"] = DetectedLanguage,
        ["segment_count"] = Segments.Count
    };

    public string GetRecentText(double windowSeconds = 60.0)
    {
        if (Segments.Count == 0)
            return "";

        var lastTs = Segments[^1].EndTs;
        var cutoff = lastTs - windowSeconds;
        return string.Join(Environment.NewLine,
            Segments.Where(s => s.EndTs >= cutoff).Select(s => s.Formatted()));
    }

    public IReadOnlyList<string> GetRecentOtherTurns(double windowSeconds = 120.0)
    {
        if (Segments.Count == 0)
            return Array.Empty<string>();

        var lastTs = Segments[^1].EndTs;
        var cutoff = lastTs - windowSeconds;
        var recent = Segments.Where(s => s.EndTs >= cutoff).ToList();
        var turns = new List<string>();
        var current = new List<string>();

        foreach (var segment in recent)
        {
            if (string.Equals(segment.Speaker, "other", StringComparison.OrdinalIgnoreCase))
                current.Add(segment.Text.Trim());
            else
            {
                FlushTurn(current, turns);
                current.Clear();
            }
        }

        FlushTurn(current, turns);
        return turns;
    }

    private static void FlushTurn(List<string> current, List<string> turns)
    {
        if (current.Count == 0)
            return;

        var merged = string.Join(' ', current.Where(t => !string.IsNullOrWhiteSpace(t))).Trim();
        if (!string.IsNullOrEmpty(merged))
            turns.Add(merged);
    }

    public static string SlugifyTitle(string title, int maxLen = 48)
    {
        var cleaned = SlugRegex.Replace((title ?? "").Trim(), "_").Trim('_').ToLowerInvariant();
        if (cleaned.Length > maxLen)
            cleaned = cleaned[..maxLen].TrimEnd('_');
        return cleaned;
    }
}
