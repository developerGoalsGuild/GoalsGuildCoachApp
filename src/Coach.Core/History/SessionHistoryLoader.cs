using System.Globalization;
using System.Text.Json;
using Coach.Core.Engagement;

namespace Coach.Core.History;

public sealed class SessionHistoryEntry
{
    public required string SessionDir { get; init; }
    public string Name { get; init; } = "";
    public string DateTimeDisplay { get; init; } = "";
    public string Source { get; init; } = "";
    public string Score { get; init; } = "";
    public DateOnly ActivityDate { get; init; }
    public bool IsPractice { get; init; }
    public bool HasOverdueActions { get; init; }
}

public static class SessionHistoryLoader
{
    public static IReadOnlyList<SessionHistoryEntry> LoadAll(string sessionsDir, DateOnly? today = null)
    {
        today ??= DateOnly.FromDateTime(DateTime.Today);
        var entries = new List<SessionHistoryEntry>();

        foreach (var session in EngagementMetrics.IterateParsedSessions(sessionsDir))
        {
            var folderName = Path.GetFileName(session.Path);
            var source = ResolveSource(folderName, session);
            var score = session.OverallScore is not null
                ? $"{session.OverallScore.Value.ToString(CultureInfo.InvariantCulture)}/10"
                : "—";

            entries.Add(new SessionHistoryEntry
            {
                SessionDir = session.Path,
                Name = string.IsNullOrWhiteSpace(session.Name) ? folderName : session.Name,
                DateTimeDisplay = FormatFolderDateTime(folderName),
                Source = source,
                Score = score,
                ActivityDate = session.ActivityDate,
                IsPractice = session.IsPractice,
                HasOverdueActions = HasOverdueActions(session, today.Value)
            });
        }

        return entries;
    }

    public static IReadOnlyList<SessionHistoryEntry> Filter(
        IReadOnlyList<SessionHistoryEntry> entries,
        string filter,
        DateOnly? today = null)
    {
        today ??= DateOnly.FromDateTime(DateTime.Today);
        return filter switch
        {
            "this_week" => FilterThisWeek(entries, today.Value),
            "practice" => entries.Where(e => e.IsPractice).ToList(),
            "overdue" => entries.Where(e => e.HasOverdueActions).ToList(),
            _ => entries.ToList()
        };
    }

    private static List<SessionHistoryEntry> FilterThisWeek(
        IReadOnlyList<SessionHistoryEntry> entries,
        DateOnly today)
    {
        var (weekStart, weekEnd) = EngagementMetrics.CurrentWeekBounds(today);
        return entries
            .Where(e => e.ActivityDate >= weekStart && e.ActivityDate <= weekEnd)
            .ToList();
    }

    public static bool HasOverdueActions(ParsedSession session, DateOnly today)
    {
        foreach (var action in session.Actions)
        {
            if (EngagementMetrics.NormalizeActionStatus(action) == "done")
                continue;

            if (!action.TryGetValue("due_date", out var dueEl))
                continue;

            var dueText = dueEl.GetString();
            if (string.IsNullOrWhiteSpace(dueText))
                continue;

            if (!DateOnly.TryParse(dueText.Trim()[..Math.Min(10, dueText.Trim().Length)], out var due))
                continue;

            if (due < today)
                return true;
        }

        return false;
    }

    private static string ResolveSource(string folderName, ParsedSession session)
    {
        if (session.Manifest?.TryGetValue("session_metadata", out var metaEl) == true &&
            metaEl.ValueKind == JsonValueKind.Object &&
            metaEl.TryGetProperty("source", out var sourceEl))
        {
            var metaSource = sourceEl.GetString();
            if (!string.IsNullOrWhiteSpace(metaSource))
                return metaSource;
        }

        var match = EngagementMetrics.SessionDirRegex.Match(folderName);
        if (!match.Success)
            return "manual";

        var suffix = match.Groups[4].Value;
        if (string.IsNullOrWhiteSpace(suffix))
            return "manual";

        return suffix.Split('_', 2)[0].ToLowerInvariant();
    }

    private static string FormatFolderDateTime(string folderName)
    {
        var match = EngagementMetrics.SessionDirRegex.Match(folderName);
        if (!match.Success)
            return folderName;

        var datePart = match.Groups[1].Value;
        var hour = match.Groups[2].Value;
        var minute = match.Groups[3].Value;
        return $"{datePart} {hour}:{minute}";
    }
}
