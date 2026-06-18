using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Coach.App.I18n;

namespace Coach.App.Services;

public static class ReviewContentHelper
{
    private static readonly Regex TranscriptLine = new(
        @"^\[?\d{1,2}:\d{2}(?::\d{2})?\]?\s*\[(Me|Other)\]\s*(.+)$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static string FormatSummaryText(IReadOnlyDictionary<string, object?> summary)
    {
        if (summary.Count == 0)
            return "";

        var parts = new List<string>();
        var executive = GetString(summary, "executive_summary", "summary", "text");
        if (!string.IsNullOrWhiteSpace(executive))
            parts.Add(executive);

        var hr = GetString(summary, "hr_assessment");
        if (!string.IsNullOrWhiteSpace(hr))
            parts.Add($"HR assessment:\n{hr}");

        AppendKeyPoints(parts, summary);
        AppendNotableMoments(parts, summary);

        return parts.Count > 0
            ? string.Join("\n\n", parts)
            : JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true });
    }

    public static string FormatFeedbackText(IReadOnlyDictionary<string, object?> feedback)
    {
        if (feedback.Count == 0)
            return "";

        var parts = new List<string>();

        var breakdown = GetScoreBreakdown(feedback);
        if (breakdown.Count > 0)
        {
            var bits = breakdown.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}: {kv.Value}/10");
            parts.Add($"{Strings.T("review_score_breakdown")} {string.Join(" · ", bits)}");
            parts.Add("");
        }

        AppendBulletSection(parts, Strings.T("review_strengths"), GetStringList(feedback, "strengths"));

        var improvements = GetStringList(feedback, "improvements", "areas_for_improvement");
        AppendBulletSection(parts, Strings.T("review_improvements"), improvements);

        var tips = GetStringList(feedback, "next_session_tips", "tips_for_next_time");
        AppendBulletSection(parts, Strings.T("review_tips"), tips);

        var compliance = GetString(feedback, "hr_compliance_notes");
        if (!string.IsNullOrWhiteSpace(compliance))
        {
            parts.Add(Strings.T("review_hr_compliance"));
            parts.Add(compliance);
            parts.Add("");
        }

        var examples = GetObjectList(feedback, "improvement_examples");
        if (examples.Count > 0)
        {
            parts.Add(Strings.T("review_references_from_call"));
            parts.Add("");
            foreach (var example in examples)
            {
                var timestamp = GetString(example, "timestamp");
                var topic = GetString(example, "topic");
                var quote = GetString(example, "quote_from_call", "quote");
                var issue = GetString(example, "issue");
                var better = GetString(example, "better_example", "better");

                if (string.IsNullOrWhiteSpace(quote) &&
                    string.IsNullOrWhiteSpace(issue) &&
                    string.IsNullOrWhiteSpace(better))
                {
                    continue;
                }

                var header = string.Join(" · ", new[] { timestamp, topic }.Where(s => !string.IsNullOrWhiteSpace(s)));
                if (!string.IsNullOrWhiteSpace(header))
                    parts.Add(header);

                if (!string.IsNullOrWhiteSpace(quote))
                    parts.Add($"{Strings.T("review_you_said")} \"{quote}\"");

                if (!string.IsNullOrWhiteSpace(issue))
                    parts.Add($"{Strings.T("review_issue")} {issue}");

                if (!string.IsNullOrWhiteSpace(better))
                    parts.Add($"{Strings.T("review_better")} {better}");

                parts.Add("");
            }
        }

        if (parts.Count == 0)
            return Strings.T("review_no_feedback");

        return string.Join("\n", parts).TrimEnd();
    }

    public static List<Dictionary<string, object?>> NormalizeActions(IEnumerable<object> actions)
    {
        var result = new List<Dictionary<string, object?>>();
        foreach (var action in actions)
        {
            if (action is Dictionary<string, object?> dict)
            {
                result.Add(dict);
                continue;
            }

            if (action is IReadOnlyDictionary<string, object?> readOnly)
            {
                result.Add(readOnly.ToDictionary(kv => kv.Key, kv => kv.Value));
                continue;
            }

            result.Add(new Dictionary<string, object?> { ["title"] = action.ToString() ?? "" });
        }

        return result;
    }

    public static List<ReviewQuestionRow> BuildQuestions(
        string? sessionDir,
        IReadOnlyDictionary<string, object?> feedback)
    {
        var questions = new List<ReviewQuestionRow>();
        var examples = GetObjectList(feedback, "improvement_examples");

        if (!string.IsNullOrWhiteSpace(sessionDir))
        {
            var qaPath = Path.Combine(sessionDir, "qa_pairs.json");
            if (File.Exists(qaPath))
            {
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(qaPath));
                    if (doc.RootElement.TryGetProperty("qa_pairs", out var pairsEl) &&
                        pairsEl.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var pair in pairsEl.EnumerateArray())
                        {
                            if (pair.ValueKind != JsonValueKind.Object)
                                continue;

                            questions.Add(new ReviewQuestionRow
                            {
                                Question = GetJsonString(pair, "question"),
                                Answer = GetJsonString(pair, "answer"),
                                BetterAnswer = GetJsonString(pair, "improvement_better")
                            });
                        }

                        EnrichQaWithFeedback(questions, examples);
                        if (questions.Count > 0)
                            return questions;
                    }
                }
                catch
                {
                    // Fall through to transcript / feedback sources.
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(sessionDir))
        {
            var transcriptPath = Path.Combine(sessionDir, "transcript.txt");
            if (File.Exists(transcriptPath))
            {
                try
                {
                    questions = ParseTranscriptQa(File.ReadAllText(transcriptPath));
                    EnrichQaWithFeedback(questions, examples);
                    if (questions.Count > 0)
                        return questions;
                }
                catch
                {
                    questions = [];
                }
            }
        }

        if (questions.Count == 0 && examples.Count > 0)
        {
            foreach (var example in examples)
            {
                var topic = GetString(example, "timestamp", "topic");
                var quote = GetString(example, "quote_from_call", "quote");
                var better = GetString(example, "better_example", "better");
                questions.Add(new ReviewQuestionRow
                {
                    Question = string.IsNullOrWhiteSpace(topic) ? "—" : topic,
                    Answer = quote,
                    BetterAnswer = better
                });
            }
        }

        return questions;
    }

    public static List<ReviewQuestionRow> ParseTranscriptQa(string transcriptText)
    {
        var turns = new List<(string Speaker, string Text)>();
        string? currentSpeaker = null;
        var currentLines = new List<string>();

        void Flush()
        {
            if (currentSpeaker is not null && currentLines.Count > 0)
            {
                var merged = string.Join(" ", currentLines.Where(s => !string.IsNullOrWhiteSpace(s))).Trim();
                if (!string.IsNullOrEmpty(merged))
                    turns.Add((currentSpeaker, merged));
            }

            currentSpeaker = null;
            currentLines.Clear();
        }

        foreach (var line in transcriptText.Split('\n'))
        {
            var trimmed = line.Trim();
            if (string.IsNullOrEmpty(trimmed))
                continue;

            var match = TranscriptLine.Match(trimmed);
            if (!match.Success)
                continue;

            var speaker = match.Groups[1].Value.ToLowerInvariant();
            var text = match.Groups[2].Value.Trim();
            if (speaker is not ("me" or "other"))
                continue;

            if (speaker != currentSpeaker)
            {
                Flush();
                currentSpeaker = speaker;
            }

            currentLines.Add(text);
        }

        Flush();

        var pairs = new List<ReviewQuestionRow>();
        for (var i = 0; i < turns.Count; i++)
        {
            var (speaker, text) = turns[i];
            if (speaker != "other")
                continue;

            var answerParts = new List<string>();
            var j = i + 1;
            while (j < turns.Count && turns[j].Speaker == "me")
            {
                answerParts.Add(turns[j].Text);
                j++;
            }

            pairs.Add(new ReviewQuestionRow
            {
                Question = text,
                Answer = string.Join(" ", answerParts).Trim(),
                BetterAnswer = ""
            });
            i = j > i + 1 ? j - 1 : i;
        }

        return pairs;
    }

    private static void EnrichQaWithFeedback(
        List<ReviewQuestionRow> qaPairs,
        List<Dictionary<string, object?>> improvementExamples)
    {
        if (improvementExamples.Count == 0 || qaPairs.Count == 0)
            return;

        foreach (var example in improvementExamples)
        {
            var quote = GetString(example, "quote_from_call", "quote");
            var better = GetString(example, "better_example", "better");
            if (string.IsNullOrWhiteSpace(quote) || string.IsNullOrWhiteSpace(better))
                continue;

            foreach (var row in qaPairs)
            {
                var answer = row.Answer.Trim();
                if (answer.Length == 0)
                    continue;

                if (answer.Contains(quote, StringComparison.Ordinal) ||
                    quote.Contains(answer, StringComparison.Ordinal))
                {
                    row.BetterAnswer = better;
                    break;
                }
            }
        }
    }

    private static string GetJsonString(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var value))
            return "";

        return value.ValueKind == JsonValueKind.String
            ? (value.GetString() ?? "").Trim()
            : value.ToString().Trim();
    }

    private static void AppendKeyPoints(List<string> parts, IReadOnlyDictionary<string, object?> summary)
    {
        if (!summary.TryGetValue("key_points", out var raw) || raw is null)
            return;

        var lines = new List<string>();
        switch (raw)
        {
            case JsonElement { ValueKind: JsonValueKind.Array } array:
                foreach (var item in array.EnumerateArray())
                    lines.Add($"• {ElementToString(item)}");
                break;
            case IEnumerable<object> list:
                foreach (var item in list)
                    lines.Add($"• {item}");
                break;
            default:
                lines.Add(raw.ToString() ?? "");
                break;
        }

        if (lines.Count > 0)
            parts.Add("Key points:\n" + string.Join("\n", lines));
    }

    private static void AppendNotableMoments(List<string> parts, IReadOnlyDictionary<string, object?> summary)
    {
        if (!summary.TryGetValue("notable_moments", out var raw) || raw is not JsonElement array ||
            array.ValueKind != JsonValueKind.Array)
            return;

        var lines = new List<string>();
        foreach (var item in array.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
                continue;
            var moment = item.TryGetProperty("moment", out var m) ? m.GetString() : "";
            var what = item.TryGetProperty("what", out var w) ? w.GetString() : "";
            var significance = item.TryGetProperty("significance", out var s) ? s.GetString() : "";
            var line = new StringBuilder();
            if (!string.IsNullOrWhiteSpace(moment))
                line.Append($"[{moment}] ");
            if (!string.IsNullOrWhiteSpace(what))
                line.Append(what);
            if (!string.IsNullOrWhiteSpace(significance))
                line.Append($" — {significance}");
            if (line.Length > 0)
                lines.Add($"• {line}");
        }

        if (lines.Count > 0)
            parts.Add("Notable moments:\n" + string.Join("\n", lines));
    }

    private static void AppendBulletSection(List<string> parts, string title, List<string> items)
    {
        if (items.Count == 0)
            return;

        parts.Add(title);
        parts.AddRange(items.Select(item => $"• {item}"));
        parts.Add("");
    }

    private static Dictionary<string, int> GetScoreBreakdown(IReadOnlyDictionary<string, object?> feedback)
    {
        if (!feedback.TryGetValue("score_breakdown", out var raw) || raw is null)
            return new Dictionary<string, int>();

        var result = new Dictionary<string, int>();
        switch (raw)
        {
            case JsonElement { ValueKind: JsonValueKind.Object } obj:
                foreach (var prop in obj.EnumerateObject())
                {
                    if (int.TryParse(prop.Value.ToString(), out var score))
                        result[prop.Name] = score;
                }
                break;
            case IReadOnlyDictionary<string, object?> dict:
                foreach (var (key, value) in dict)
                {
                    if (int.TryParse(value?.ToString(), out var score))
                        result[key] = score;
                }
                break;
        }

        return result;
    }

    private static List<string> GetStringList(IReadOnlyDictionary<string, object?> dict, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (!dict.TryGetValue(key, out var raw) || raw is null)
                continue;

            var items = ExtractStringItems(raw);
            if (items.Count > 0)
                return items;
        }

        return [];
    }

    private static List<string> ExtractStringItems(object raw)
    {
        switch (raw)
        {
            case string text when !string.IsNullOrWhiteSpace(text):
                return [text];
            case JsonElement { ValueKind: JsonValueKind.Array } array:
                return array.EnumerateArray()
                    .Select(ElementToString)
                    .Where(s => !string.IsNullOrWhiteSpace(s))
                    .ToList();
            case JsonElement { ValueKind: JsonValueKind.String } str:
                var value = str.GetString();
                return string.IsNullOrWhiteSpace(value) ? [] : [value];
            case IEnumerable<string> strings:
                return strings.Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
            case IEnumerable<object> objects:
                return objects.Select(o => o?.ToString() ?? "")
                    .Where(s => !string.IsNullOrWhiteSpace(s))
                    .ToList();
            default:
                var fallback = raw.ToString();
                return string.IsNullOrWhiteSpace(fallback) ? [] : [fallback];
        }
    }

    private static List<Dictionary<string, object?>> GetObjectList(
        IReadOnlyDictionary<string, object?> dict,
        string key)
    {
        if (!dict.TryGetValue(key, out var raw) || raw is null)
            return [];

        if (raw is JsonElement { ValueKind: JsonValueKind.Array } array)
        {
            var result = new List<Dictionary<string, object?>>();
            foreach (var item in array.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object)
                    continue;

                var obj = new Dictionary<string, object?>();
                foreach (var prop in item.EnumerateObject())
                    obj[prop.Name] = prop.Value;
                result.Add(obj);
            }

            return result;
        }

        if (raw is IEnumerable<object> objects)
        {
            return objects
                .Select(o => o switch
                {
                    Dictionary<string, object?> d => d,
                    IReadOnlyDictionary<string, object?> ro => ro.ToDictionary(kv => kv.Key, kv => kv.Value),
                    _ => null
                })
                .Where(d => d is not null)
                .Cast<Dictionary<string, object?>>()
                .ToList();
        }

        return [];
    }

    private static string GetString(IReadOnlyDictionary<string, object?> dict, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (!dict.TryGetValue(key, out var value) || value is null)
                continue;

            var text = value switch
            {
                JsonElement { ValueKind: JsonValueKind.String } el => el.GetString(),
                JsonElement el => el.ToString(),
                _ => value.ToString()
            };

            if (!string.IsNullOrWhiteSpace(text))
                return text;
        }

        return "";
    }

    private static string ElementToString(JsonElement element) =>
        element.ValueKind switch
        {
            JsonValueKind.String => element.GetString() ?? "",
            _ => element.ToString()
        };

    public static (string WentBetter, string ChangeNext, bool Enabled) LoadReflection(string? sessionDir)
    {
        if (string.IsNullOrWhiteSpace(sessionDir))
            return ("", "", false);

        var manifestPath = Path.Combine(sessionDir, "manifest.json");
        if (!File.Exists(manifestPath))
            return ("", "", false);

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(manifestPath));
            if (!doc.RootElement.TryGetProperty("session_metadata", out var metaEl) ||
                metaEl.ValueKind != JsonValueKind.Object ||
                !metaEl.TryGetProperty("engagement", out var engEl) ||
                engEl.ValueKind != JsonValueKind.Object ||
                !engEl.TryGetProperty("reflection", out var refEl) ||
                refEl.ValueKind != JsonValueKind.Object)
            {
                return ("", "", true);
            }

            var wentBetter = refEl.TryGetProperty("went_better", out var wb) ? wb.GetString()?.Trim() ?? "" : "";
            var changeNext = refEl.TryGetProperty("change_next", out var cn) ? cn.GetString()?.Trim() ?? "" : "";
            return (wentBetter, changeNext, true);
        }
        catch
        {
            return ("", "", true);
        }
    }
}

public sealed class ReviewQuestionRow
{
    public string Question { get; set; } = "";
    public string Answer { get; set; } = "";
    public string BetterAnswer { get; set; } = "";
}
