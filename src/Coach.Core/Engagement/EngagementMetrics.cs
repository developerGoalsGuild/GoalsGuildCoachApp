using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;

namespace Coach.Core.Engagement;

public static class EngagementMetrics
{
    public static readonly Regex SessionDirRegex = new(
        @"^(\d{4}-\d{2}-\d{2})_(\d{2})-(\d{2})(?:_(.+))?$",
        RegexOptions.Compiled);

    private static readonly (string Keyword, string Label)[] ThemeKeywords =
    {
        ("star", "STAR / structure"),
        ("structure", "STAR / structure"),
        ("framework", "STAR / structure"),
        ("specific", "Specificity & examples"),
        ("example", "Specificity & examples"),
        ("metric", "Specificity & examples"),
        ("quantif", "Specificity & examples"),
        ("clarity", "Clarity"),
        ("vague", "Clarity"),
        ("confidence", "Confidence & delivery"),
        ("pace", "Confidence & delivery"),
        ("nervous", "Confidence & delivery"),
        ("tone", "Confidence & delivery"),
        ("rapport", "Rapport"),
        ("listen", "Rapport"),
        ("question", "Rapport"),
        ("technical", "Technical depth"),
        ("deep", "Technical depth")
    };

    public static DateOnly? SessionFolderDate(string dirName) => ParseActivityDate(dirName);

    public static string NormalizeActionStatus(IReadOnlyDictionary<string, JsonElement>? action)
    {
        var status = action is null
            ? "todo"
            : action.TryGetValue("status", out var value)
                ? value.GetString() ?? "todo"
                : "todo";

        status = status.Trim().ToLowerInvariant();
        return status switch
        {
            "done" or "complete" or "completed" => "done",
            "in_progress" or "inprogress" or "doing" => "in_progress",
            _ => "todo"
        };
    }

    public static int StreakDays(ISet<DateOnly> activityDates, DateOnly? today = null)
    {
        today ??= DateOnly.FromDateTime(DateTime.Today);
        if (activityDates.Count == 0)
            return 0;

        var cursor = activityDates.Contains(today.Value) ? today.Value : today.Value.AddDays(-1);
        var streak = 0;
        while (activityDates.Contains(cursor))
        {
            streak++;
            cursor = cursor.AddDays(-1);
        }

        return streak;
    }

    public static (DateOnly Start, DateOnly End) CurrentWeekBounds(DateOnly? today = null)
    {
        today ??= DateOnly.FromDateTime(DateTime.Today);
        var monday = today.Value.AddDays(-(((int)today.Value.DayOfWeek + 6) % 7));
        return (monday, monday.AddDays(6));
    }

    public static IEnumerable<ParsedSession> IterateParsedSessions(string sessionsDir)
    {
        if (!Directory.Exists(sessionsDir))
            yield break;

        foreach (var dir in Directory.GetDirectories(sessionsDir).OrderByDescending(Path.GetFileName))
            if (LoadSessionFromDir(dir) is { } session)
                yield return session;
    }

    public static (string? Primary, string? Secondary) ExtractFocusThemes(
        IReadOnlyList<ParsedSession> sessions,
        int maxSessions = 25)
    {
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var session in sessions.Take(maxSessions))
        {
            var feedback = session.Feedback;
            if (feedback.TryGetValue("areas_for_improvement", out var impEl) ||
                feedback.TryGetValue("improvements", out impEl))
            {
                foreach (var line in EnumerateStrings(impEl))
                    CountThemes(line, counts);
            }

            if (feedback.TryGetValue("improvement_examples", out var examplesEl) &&
                examplesEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var ex in examplesEl.EnumerateArray())
                {
                    if (ex.ValueKind != JsonValueKind.Object)
                        continue;
                    if (ex.TryGetProperty("topic", out var topicEl))
                    {
                        var topic = topicEl.GetString()?.Trim();
                        if (!string.IsNullOrEmpty(topic))
                        {
                            counts.TryGetValue(topic, out var topicCount);
                            counts[topic] = topicCount + 1;
                        }
                    }
                }
            }
        }

        if (counts.Count == 0)
            return (null, null);

        var sorted = counts.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key).ToList();
        var primary = sorted[0].Key;
        string? secondary = sorted.Count > 1 ? sorted[1].Key : null;
        if (secondary == primary)
            secondary = sorted.Count > 2 ? sorted[2].Key : null;
        return (primary, secondary);
    }

    public static EngagementSnapshot ComputeEngagementSnapshot(
        string sessionsDir,
        int weeklyGoal = 3,
        DateOnly? today = null)
    {
        today ??= DateOnly.FromDateTime(DateTime.Today);
        var (weekStart, weekEnd) = CurrentWeekBounds(today);
        var prevWeekEnd = weekStart.AddDays(-1);
        var prevWeekStart = prevWeekEnd.AddDays(-6);

        var sessions = IterateParsedSessions(sessionsDir).ToList();
        var activityDates = sessions.Select(s => s.ActivityDate).ToHashSet();

        var sessionsThisWeek = sessions.Count(s => s.ActivityDate >= weekStart && s.ActivityDate <= weekEnd);
        var interviewWeek = sessions.Count(s =>
            s.ActivityDate >= weekStart && s.ActivityDate <= weekEnd && !s.IsPractice);
        var practiceWeek = sessions.Count(s =>
            s.ActivityDate >= weekStart && s.ActivityDate <= weekEnd && s.IsPractice);

        var (openActions, doneWeek, overdue, _) =
            AggregateActions(sessions, today.Value, weekStart, weekEnd);
        var (primary, secondary) = ExtractFocusThemes(sessions);
        var avgThis = ScoreAverageForWeek(sessions, weekStart, weekEnd);
        var avgPrev = ScoreAverageForWeek(sessions, prevWeekStart, prevWeekEnd);
        double? trend = avgThis is not null && avgPrev is not null
            ? Math.Round(avgThis.Value - avgPrev.Value, 2)
            : null;

        var doneTotal = sessions.SelectMany(s => s.Actions)
            .Count(a => NormalizeActionStatus(a) == "done");
        double? completion = doneTotal + openActions > 0
            ? Math.Round((double)doneTotal / (doneTotal + openActions), 3)
            : null;

        var recentScores = sessions
            .Where(s => s.OverallScore is not null)
            .OrderBy(s => s.ActivityDate)
            .ThenBy(s => s.Path)
            .Select(s => s.OverallScore!.Value)
            .TakeLast(12)
            .ToList();

        return new EngagementSnapshot
        {
            Streak = StreakDays(activityDates, today),
            SessionsThisWeek = sessionsThisWeek,
            InterviewSessionsThisWeek = interviewWeek,
            PracticeSessionsThisWeek = practiceWeek,
            WeeklyGoal = Math.Clamp(weeklyGoal <= 0 ? 3 : weeklyGoal, 1, 14),
            OpenActions = openActions,
            CompletedActionsThisWeek = doneWeek,
            OverdueActions = overdue,
            PrimaryFocus = primary,
            SecondaryFocus = secondary,
            ScoreAvgThisWeek = avgThis,
            ScoreAvgPrevWeek = avgPrev,
            ScoreTrendDelta = trend,
            ActionCompletionRate = completion,
            RecentScores = recentScores
        };
    }

    public static string BuildWeeklyDigestMarkdown(
        EngagementSnapshot snapshot,
        string sessionsDir,
        DateOnly? today = null,
        string title = "Weekly coaching digest")
    {
        today ??= DateOnly.FromDateTime(DateTime.Today);
        var (weekStart, weekEnd) = CurrentWeekBounds(today);
        var weekSessions = IterateParsedSessions(sessionsDir)
            .Where(s => s.ActivityDate >= weekStart && s.ActivityDate <= weekEnd)
            .ToList();

        var lines = new List<string>
        {
            $"# {title}",
            "",
            $"**Week:** {weekStart:yyyy-MM-dd} – {weekEnd:yyyy-MM-dd}",
            $"**Generated:** {DateTime.Now:yyyy-MM-dd HH:mm}",
            "",
            "## Summary",
            "",
            $"- Sessions this week: **{snapshot.SessionsThisWeek}** (goal: {snapshot.WeeklyGoal})",
            $"  - Interviews: {snapshot.InterviewSessionsThisWeek}",
            $"  - Practice: {snapshot.PracticeSessionsThisWeek}",
            $"- Current streak (days with activity): **{snapshot.Streak}**",
            $"- Open action items (all time): **{snapshot.OpenActions}**",
            $"- Actions completed this week: **{snapshot.CompletedActionsThisWeek}**",
            $"- Overdue actions (past due, not done): **{snapshot.OverdueActions}**",
            ""
        };

        if (snapshot.ScoreAvgThisWeek is not null)
            lines.Add($"- Average score this week: **{snapshot.ScoreAvgThisWeek}/10**");
        if (snapshot.ScoreTrendDelta is not null)
            lines.Add($"- Score vs previous week: **{snapshot.ScoreTrendDelta:+0.00;-0.00}** (this − prev)");
        lines.Add("");

        if (!string.IsNullOrEmpty(snapshot.PrimaryFocus))
        {
            lines.AddRange(["## Focus themes", "", $"- Primary: **{snapshot.PrimaryFocus}**"]);
            if (!string.IsNullOrEmpty(snapshot.SecondaryFocus))
                lines.Add($"- Secondary: **{snapshot.SecondaryFocus}**");
            lines.Add("");
        }

        lines.AddRange(["## Sessions this week", ""]);
        if (weekSessions.Count == 0)
            lines.Add("_No sessions in this week._");
        else
        {
            foreach (var session in weekSessions.OrderByDescending(s => s.ActivityDate))
            {
                var kind = session.IsPractice ? "Practice" : "Interview";
                var score = session.OverallScore is not null ? $"{session.OverallScore}/10" : "—";
                var name = string.IsNullOrEmpty(session.Name) ? Path.GetFileName(session.Path) : session.Name;
                lines.Add($"- **{session.ActivityDate:yyyy-MM-dd}** — {kind} — {name} — score {score}");
            }
        }

        lines.Add("");
        var reflectionLines = new List<string>();
        foreach (var session in weekSessions.OrderByDescending(s => s.ActivityDate))
        {
            if (session.Manifest is null)
                continue;

            if (!session.Manifest.TryGetValue("session_metadata", out var metaEl) ||
                metaEl.ValueKind != JsonValueKind.Object)
                continue;
            if (!metaEl.TryGetProperty("engagement", out var engEl) || engEl.ValueKind != JsonValueKind.Object)
                continue;
            if (!engEl.TryGetProperty("reflection", out var refEl) || refEl.ValueKind != JsonValueKind.Object)
                continue;

            var wentBetter = refEl.TryGetProperty("went_better", out var wb) ? wb.GetString()?.Trim() : null;
            var changeNext = refEl.TryGetProperty("change_next", out var cn) ? cn.GetString()?.Trim() : null;
            if (string.IsNullOrEmpty(wentBetter) && string.IsNullOrEmpty(changeNext))
                continue;

            var name = string.IsNullOrEmpty(session.Name) ? Path.GetFileName(session.Path) : session.Name;
            reflectionLines.Add($"### {session.ActivityDate:yyyy-MM-dd} — {name}");
            if (!string.IsNullOrEmpty(wentBetter))
                reflectionLines.Add($"- Went better: {wentBetter}");
            if (!string.IsNullOrEmpty(changeNext))
                reflectionLines.Add($"- Change next time: {changeNext}");
            reflectionLines.Add("");
        }

        if (reflectionLines.Count > 0)
        {
            lines.Add("## Self-reflection notes");
            lines.Add("");
            lines.AddRange(reflectionLines);
        }

        return string.Join(Environment.NewLine, lines);
    }

    internal static ParsedSession? LoadSessionFromDir(string dir)
    {
        var name = Path.GetFileName(dir);
        if (!SessionDirRegex.IsMatch(name))
            return null;

        var activityDate = ParseActivityDate(name);
        if (activityDate is null)
            return null;

        var manifestPath = Path.Combine(dir, "manifest.json");
        var summaryPath = Path.Combine(dir, "summary.md");
        var tasksPath = Path.Combine(dir, "tasks.json");
        var hasQa = File.Exists(Path.Combine(dir, "qa_pairs.json"));

        var summary = new Dictionary<string, JsonElement>();
        var actions = new List<Dictionary<string, JsonElement>>();
        var feedback = new Dictionary<string, JsonElement>();
        Dictionary<string, JsonElement>? manifest = null;
        var sessionName = "";

        if (File.Exists(manifestPath))
        {
            try
            {
                manifest = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(
                    File.ReadAllText(manifestPath));
                if (manifest is not null)
                {
                    if (manifest.TryGetValue("summary", out var summaryEl) && summaryEl.ValueKind == JsonValueKind.Object)
                        summary = summaryEl.EnumerateObject()
                            .ToDictionary(p => p.Name, p => p.Value, StringComparer.OrdinalIgnoreCase);
                    if (manifest.TryGetValue("actions", out var actionsEl) && actionsEl.ValueKind == JsonValueKind.Array)
                        actions = actionsEl.EnumerateArray()
                            .Where(e => e.ValueKind == JsonValueKind.Object)
                            .Select(e => e.EnumerateObject()
                                .ToDictionary(p => p.Name, p => p.Value, StringComparer.OrdinalIgnoreCase))
                            .ToList();
                    if (manifest.TryGetValue("feedback", out var feedbackEl) && feedbackEl.ValueKind == JsonValueKind.Object)
                        feedback = feedbackEl.EnumerateObject()
                            .ToDictionary(p => p.Name, p => p.Value, StringComparer.OrdinalIgnoreCase);
                    if (manifest.TryGetValue("name", out var nameEl))
                        sessionName = nameEl.GetString() ?? "";
                }
            }
            catch
            {
                manifest = null;
            }
        }

        if (summary.Count == 0 && File.Exists(summaryPath))
        {
            var parsed = SummaryMarkdownParser.Parse(summaryPath);
            if (parsed.Feedback.Count > 0)
                feedback = parsed.Feedback;
        }

        if (actions.Count == 0 && File.Exists(tasksPath))
        {
            try
            {
                var tasks = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(File.ReadAllText(tasksPath));
                if (tasks?.TryGetValue("actions", out var actionsEl) == true &&
                    actionsEl.ValueKind == JsonValueKind.Array)
                {
                    actions = actionsEl.EnumerateArray()
                        .Where(e => e.ValueKind == JsonValueKind.Object)
                        .Select(e => e.EnumerateObject()
                            .ToDictionary(p => p.Name, p => p.Value, StringComparer.OrdinalIgnoreCase))
                        .ToList();
                }
            }
            catch
            {
            }
        }

        string? source = null;
        if (manifest?.TryGetValue("session_metadata", out var metaEl) == true &&
            metaEl.ValueKind == JsonValueKind.Object &&
            metaEl.TryGetProperty("source", out var sourceEl))
            source = sourceEl.GetString();

        var isPractice = IsPracticePath(name, source, hasQa);
        double? overallScore = null;
        if (feedback.TryGetValue("overall_score", out var scoreEl))
        {
            if (scoreEl.ValueKind == JsonValueKind.Number)
                overallScore = scoreEl.GetDouble();
            else if (double.TryParse(scoreEl.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedScore))
                overallScore = parsedScore;
        }

        return new ParsedSession
        {
            Path = dir,
            ActivityDate = activityDate.Value,
            IsPractice = isPractice,
            OverallScore = overallScore,
            Actions = actions,
            Feedback = feedback,
            Manifest = manifest,
            Name = sessionName
        };
    }

    private static bool IsPracticePath(string pathName, string? metaSource, bool hasQaPairs)
    {
        if (hasQaPairs)
            return true;
        if (string.Equals(metaSource, "practice", StringComparison.OrdinalIgnoreCase))
            return true;
        return pathName.Contains("_practice", StringComparison.OrdinalIgnoreCase);
    }

    private static DateOnly? ParseActivityDate(string dirName)
    {
        var match = SessionDirRegex.Match(dirName);
        if (!match.Success)
            return null;

        var datePart = match.Groups[1].Value;
        if (!DateOnly.TryParse(datePart, out var date))
            return null;
        return date;
    }

    private static double? ScoreAverageForWeek(IEnumerable<ParsedSession> sessions, DateOnly monday, DateOnly sunday)
    {
        var scores = sessions
            .Where(s => s.OverallScore is not null && s.ActivityDate >= monday && s.ActivityDate <= sunday)
            .Select(s => s.OverallScore!.Value)
            .ToList();
        return scores.Count == 0 ? null : Math.Round(scores.Average(), 2);
    }

    private static (int Open, int DoneWeek, int Overdue, int Total) AggregateActions(
        IEnumerable<ParsedSession> sessions,
        DateOnly today,
        DateOnly weekStart,
        DateOnly weekEnd)
    {
        var open = 0;
        var doneWeek = 0;
        var overdue = 0;
        var total = 0;

        foreach (var session in sessions)
        {
            foreach (var action in session.Actions)
            {
                total++;
                var status = NormalizeActionStatus(action);
                var due = action.TryGetValue("due_date", out var dueEl)
                    ? SafeParseIsoDate(dueEl.GetString())
                    : null;
                var completedAt = action.TryGetValue("completed_at", out var completedEl)
                    ? SafeParseIsoDateTime(completedEl.GetString())
                    : null;

                if (status == "done")
                {
                    if (completedAt is not null)
                    {
                        var completedDate = DateOnly.FromDateTime(completedAt.Value.DateTime);
                        if (completedDate >= weekStart && completedDate <= weekEnd)
                            doneWeek++;
                    }
                    else if (session.ActivityDate >= weekStart && session.ActivityDate <= weekEnd)
                        doneWeek++;
                }
                else
                {
                    open++;
                    if (due is not null && due.Value < today)
                        overdue++;
                }
            }
        }

        return (open, doneWeek, overdue, total);
    }

    private static DateOnly? SafeParseIsoDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        return DateOnly.TryParse(value.Trim()[..Math.Min(10, value.Trim().Length)], out var date) ? date : null;
    }

    private static DateTimeOffset? SafeParseIsoDateTime(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        var normalized = value.Trim();
        if (normalized.EndsWith('Z'))
            normalized = normalized[..^1] + "+00:00";
        return DateTimeOffset.TryParse(normalized, out var dt) ? dt : null;
    }

    private static void CountThemes(string line, IDictionary<string, int> counts)
    {
        var low = line.ToLowerInvariant();
        foreach (var (keyword, label) in ThemeKeywords)
        {
            if (low.Contains(keyword, StringComparison.Ordinal))
            {
                counts.TryGetValue(label, out var existing);
                counts[label] = existing + 1;
            }
        }
    }

    private static IEnumerable<string> EnumerateStrings(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.String)
        {
            var value = element.GetString();
            if (!string.IsNullOrWhiteSpace(value))
                yield return value;
            yield break;
        }

        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String)
                {
                    var value = item.GetString();
                    if (!string.IsNullOrWhiteSpace(value))
                        yield return value;
                }
            }
        }
    }
}

public sealed class ParsedSession
{
    public required string Path { get; init; }
    public required DateOnly ActivityDate { get; init; }
    public required bool IsPractice { get; init; }
    public double? OverallScore { get; init; }
    public required List<Dictionary<string, JsonElement>> Actions { get; init; }
    public required Dictionary<string, JsonElement> Feedback { get; init; }
    public Dictionary<string, JsonElement>? Manifest { get; init; }
    public string Name { get; init; } = "";
}

public sealed class EngagementSnapshot
{
    public int Streak { get; init; }
    public int SessionsThisWeek { get; init; }
    public int InterviewSessionsThisWeek { get; init; }
    public int PracticeSessionsThisWeek { get; init; }
    public int WeeklyGoal { get; init; } = 3;
    public int OpenActions { get; init; }
    public int CompletedActionsThisWeek { get; init; }
    public int OverdueActions { get; init; }
    public string? PrimaryFocus { get; init; }
    public string? SecondaryFocus { get; init; }
    public double? ScoreAvgThisWeek { get; init; }
    public double? ScoreAvgPrevWeek { get; init; }
    public double? ScoreTrendDelta { get; init; }
    public double? ActionCompletionRate { get; init; }
    public List<double> RecentScores { get; init; } = new();
}

internal static class SummaryMarkdownParser
{
    public static (Dictionary<string, JsonElement> Summary, Dictionary<string, JsonElement> Feedback) Parse(
        string summaryPath)
    {
        var feedback = new Dictionary<string, JsonElement>();
        if (!File.Exists(summaryPath))
            return (new Dictionary<string, JsonElement>(), feedback);

        var text = File.ReadAllText(summaryPath);
        var scoreMatch = Regex.Match(text, @"\*\*Overall Score:\*\*\s*([0-9]+(?:\.[0-9]+)?)/10");
        if (scoreMatch.Success && double.TryParse(scoreMatch.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var score))
            feedback["overall_score"] = JsonSerializer.SerializeToElement(score);

        return (new Dictionary<string, JsonElement>(), feedback);
    }
}
