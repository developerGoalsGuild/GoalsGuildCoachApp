namespace Coach.Core.Outputs;

public sealed class MarkdownWriter
{
    public Task WriteAsync(
        string outputDir,
        IReadOnlyDictionary<string, object?> summary,
        IReadOnlyList<Dictionary<string, object?>> actions,
        IReadOnlyDictionary<string, object?> feedback,
        string fullTranscript,
        CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(outputDir);
        return Task.WhenAll(
            Task.Run(() => WriteSummary(outputDir, summary, feedback), cancellationToken),
            Task.Run(() => WriteTasks(outputDir, actions), cancellationToken),
            Task.Run(() => WriteTranscript(outputDir, fullTranscript), cancellationToken));
    }

    public static void WriteSummary(
        string outputDir,
        IReadOnlyDictionary<string, object?> summary,
        IReadOnlyDictionary<string, object?> feedback)
    {
        var now = DateTimeOffset.UtcNow.ToString("yyyy-MM-dd HH:mm") + " UTC";
        var lines = new List<string>
        {
            "# Interview Summary",
            "",
            $"**Generated:** {now}  ",
            $"**Meeting Type:** {GetString(summary, "meeting_type", "unknown")}  ",
            $"**Tone:** {GetString(summary, "tone", "neutral")}  ",
            $"**Language:** {GetString(summary, "language", "en")}  ",
            "",
            "---",
            "",
            "## Executive Summary",
            "",
            GetString(summary, "executive_summary", "_No summary available._"),
            "",
            "## Key Points",
            ""
        };

        foreach (var point in GetStringList(summary, "key_points"))
            lines.Add($"- {point}");

        var moments = GetObjectList(summary, "notable_moments");
        if (moments.Count > 0)
        {
            lines.AddRange(["", "## Notable Moments", ""]);
            foreach (var moment in moments)
            {
                var momentText = GetString(moment, "moment");
                var what = GetString(moment, "what");
                var significance = GetString(moment, "significance");
                if (!string.IsNullOrEmpty(momentText))
                    lines.Add($"**{momentText}**");
                if (!string.IsNullOrEmpty(what))
                    lines.Add($"- {what}");
                if (!string.IsNullOrEmpty(significance))
                    lines.Add($"  _Why it mattered:_ {significance}");
                lines.Add("");
            }
        }

        var participants = GetStringList(summary, "participants_noted");
        if (participants.Count > 0)
        {
            lines.AddRange(["", "## Participants Noted", ""]);
            lines.AddRange(participants.Select(p => $"- {p}"));
        }

        var hrAssessment = GetString(summary, "hr_assessment");
        if (!string.IsNullOrEmpty(hrAssessment))
            lines.AddRange(["", "## Interview Performance", "", hrAssessment]);

        if (feedback.Count > 0)
        {
            var score = feedback.TryGetValue("overall_score", out var scoreObj) ? scoreObj?.ToString() ?? "0" : "0";
            lines.AddRange(["", "---", "", "## Coaching Feedback", "", $"**Overall Score:** {score}/10", ""]);

            if (feedback.TryGetValue("score_breakdown", out var breakdownObj) &&
                breakdownObj is Dictionary<string, object?> breakdown && breakdown.Count > 0)
            {
                var parts = breakdown.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}: {kv.Value}/10");
                lines.Add("**Score breakdown:** " + string.Join(" · ", parts));
                lines.Add("");
            }

            lines.AddRange(["### Strengths", ""]);
            foreach (var strength in GetStringList(feedback, "strengths"))
                lines.Add($"- {strength}");

            lines.AddRange(["", "### Areas for Improvement"]);
            foreach (var improvement in GetStringList(feedback, "improvements"))
                lines.Add($"- {improvement}");

            var tips = GetStringList(feedback, "next_session_tips");
            if (tips.Count > 0)
            {
                lines.AddRange(["", "### Tips for Next Time"]);
                lines.AddRange(tips.Select(t => $"- {t}"));
            }

            var examples = GetObjectList(feedback, "improvement_examples");
            if (examples.Count > 0)
            {
                lines.AddRange(["", "### References from the Call", ""]);
                foreach (var example in examples)
                {
                    var timestamp = GetString(example, "timestamp");
                    var topic = GetString(example, "topic");
                    var quote = GetString(example, "quote_from_call");
                    var issue = GetString(example, "issue");
                    var better = GetString(example, "better_example");
                    if (string.IsNullOrEmpty(quote) && string.IsNullOrEmpty(issue) && string.IsNullOrEmpty(better))
                        continue;

                    var header = string.Join(" · ", new[] { timestamp, topic }.Where(s => !string.IsNullOrEmpty(s)));
                    if (!string.IsNullOrEmpty(header))
                        lines.Add($"**{header}**");
                    lines.Add("**You said:**");
                    lines.Add(!string.IsNullOrEmpty(quote) ? $"> {quote}" : "> —");
                    if (!string.IsNullOrEmpty(issue))
                        lines.Add($"**Issue:** {issue}");
                    if (!string.IsNullOrEmpty(better))
                        lines.Add($"**Better:** {better}");
                    lines.Add("");
                }
            }
        }

        File.WriteAllText(Path.Combine(outputDir, "summary.md"), string.Join(Environment.NewLine, lines));
    }

    public static void WriteTasks(string outputDir, IReadOnlyList<Dictionary<string, object?>> actions)
    {
        var lines = new List<string>
        {
            "# Action Items",
            "",
            $"_Extracted from meeting - {DateTimeOffset.UtcNow:yyyy-MM-dd}_",
            ""
        };

        if (actions.Count == 0)
        {
            lines.Add("_No action items identified._");
        }
        else
        {
            foreach (var (label, priority) in new[]
                     {
                         ("High Priority", "high"),
                         ("Medium Priority", "medium"),
                         ("Low Priority", "low")
                     })
            {
                var items = actions.Where(a => string.Equals(GetString(a, "priority"), priority,
                    StringComparison.OrdinalIgnoreCase)).ToList();
                if (items.Count == 0)
                    continue;

                lines.AddRange(["## " + label, ""]);
                foreach (var action in items)
                {
                    var due = action.TryGetValue("due_date", out var dueObj) && dueObj is not null
                        ? $" _(due: {dueObj})_"
                        : "";
                    var owner = action.TryGetValue("owner", out var ownerObj) && ownerObj is not null
                        ? $" — **{ownerObj}**"
                        : "";
                    lines.Add($"- [ ] **{GetString(action, "title")}**{owner}{due}");

                    var description = GetString(action, "description");
                    if (!string.IsNullOrEmpty(description))
                        lines.Add($"  > {description}");

                    var reference = GetString(action, "reference_from_meeting");
                    var timestamp = GetString(action, "timestamp");
                    if (!string.IsNullOrEmpty(reference))
                    {
                        lines.Add(!string.IsNullOrEmpty(timestamp)
                            ? $"  _Reference ({timestamp}):_ \"{reference}\""
                            : $"  _Reference:_ \"{reference}\"");
                    }

                    var candidate = GetString(action, "candidate_response");
                    if (!string.IsNullOrEmpty(candidate))
                        lines.Add($"  _Candidate said:_ \"{candidate}\"");

                    var whyBetter = GetString(action, "why_better");
                    if (!string.IsNullOrEmpty(whyBetter))
                        lines.Add($"  _Why better:_ {whyBetter}");
                }

                lines.Add("");
            }
        }

        File.WriteAllText(Path.Combine(outputDir, "tasks.md"), string.Join(Environment.NewLine, lines));
    }

    public static void WriteTranscript(string outputDir, string transcript)
    {
        File.WriteAllText(Path.Combine(outputDir, "transcript.txt"),
            string.IsNullOrWhiteSpace(transcript) ? "(empty transcript)" : transcript);
    }

    private static string GetString(IReadOnlyDictionary<string, object?> dict, string key, string defaultValue = "")
        => dict.TryGetValue(key, out var value) && value is not null ? value.ToString() ?? defaultValue : defaultValue;

    private static List<string> GetStringList(IReadOnlyDictionary<string, object?> dict, string key)
    {
        if (!dict.TryGetValue(key, out var value) || value is null)
            return new List<string>();

        return value switch
        {
            IEnumerable<string> strings => strings.Where(s => !string.IsNullOrWhiteSpace(s)).ToList(),
            IEnumerable<object> objects => objects.Select(o => o?.ToString() ?? "")
                .Where(s => !string.IsNullOrWhiteSpace(s)).ToList(),
            _ => new List<string>()
        };
    }

    private static List<Dictionary<string, object?>> GetObjectList(IReadOnlyDictionary<string, object?> dict, string key)
    {
        if (!dict.TryGetValue(key, out var value) || value is not IEnumerable<object> objects)
            return new List<Dictionary<string, object?>>();

        return objects.OfType<Dictionary<string, object?>>().ToList();
    }
}
