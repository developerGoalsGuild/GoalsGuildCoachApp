using System.Globalization;
using System.Text;

namespace Coach.Core.Outputs;

public sealed class ICalWriter
{
    public Task<string?> WriteAsync(
        string outputDir,
        IReadOnlyList<Dictionary<string, object?>> actions,
        IReadOnlyDictionary<string, object?> sessionMetadata,
        bool openInCalendar = false,
        CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(outputDir);
        return Task.Run(() =>
        {
            var path = WriteIcs(outputDir, actions, sessionMetadata);
            if (path is not null && openInCalendar && OperatingSystem.IsMacOS())
            {
                try
                {
                    using var process = System.Diagnostics.Process.Start("open", path);
                    process?.WaitForExit(5000);
                }
                catch
                {
                }
            }

            return path;
        }, cancellationToken);
    }

    public static string? WriteIcs(
        string outputDir,
        IReadOnlyList<Dictionary<string, object?>> actions,
        IReadOnlyDictionary<string, object?> sessionMetadata)
    {
        var source = sessionMetadata.TryGetValue("source", out var sourceObj)
            ? sourceObj?.ToString() ?? "meeting"
            : "meeting";
        var now = DateTimeOffset.UtcNow;
        var builder = new StringBuilder();
        builder.AppendLine("BEGIN:VCALENDAR");
        builder.AppendLine("PRODID:-//GoalsGuild Coach//Meeting Assistant//EN");
        builder.AppendLine("VERSION:2.0");
        builder.AppendLine("CALSCALE:GREGORIAN");
        builder.AppendLine($"X-WR-CALNAME:GoalsGuild Coach - {CultureInfo.InvariantCulture.TextInfo.ToTitleCase(source)} Actions");

        var hasEvents = false;
        foreach (var action in actions)
        {
            if (!TryParseDate(action.TryGetValue("due_date", out var dueObj) ? dueObj?.ToString() : null, out var due))
                continue;

            hasEvents = true;
            AppendEvent(builder, action, due, now);
        }

        if (!hasEvents)
        {
            AppendAllDayEvent(builder,
                $"Meeting Actions ({CultureInfo.InvariantCulture.TextInfo.ToTitleCase(source)})",
                $"Meeting had {actions.Count} action items (no due dates specified).",
                now.Date,
                now.Date.AddDays(1),
                now);
        }

        builder.AppendLine("END:VCALENDAR");
        var path = Path.Combine(outputDir, "meeting.ics");
        File.WriteAllText(path, builder.ToString(), Encoding.UTF8);
        return path;
    }

    private static void AppendEvent(
        StringBuilder builder,
        IReadOnlyDictionary<string, object?> action,
        DateOnly due,
        DateTimeOffset now)
    {
        var description = BuildDescription(action);
        var priority = action.TryGetValue("priority", out var priorityObj)
            ? priorityObj?.ToString()?.ToLowerInvariant() switch
            {
                "high" => "1",
                "low" => "9",
                _ => "5"
            }
            : "5";

        builder.AppendLine("BEGIN:VEVENT");
        builder.AppendLine($"UID:{Guid.NewGuid():N}@wingman");
        builder.AppendLine($"SUMMARY:{Escape(GetString(action, "title", "Action Item"))}");
        builder.AppendLine($"DESCRIPTION:{Escape(description)}");
        builder.AppendLine($"DTSTART;VALUE=DATE:{due:yyyyMMdd}");
        builder.AppendLine($"DTEND;VALUE=DATE:{due:yyyyMMdd}");
        builder.AppendLine($"DTSTAMP:{FormatUtc(now)}");
        builder.AppendLine($"PRIORITY:{priority}");
        if (action.TryGetValue("owner", out var owner) && owner is not null)
            builder.AppendLine($"ORGANIZER:{Escape(owner.ToString()!)}");
        builder.AppendLine("END:VEVENT");
    }

    private static void AppendAllDayEvent(
        StringBuilder builder,
        string summary,
        string description,
        DateTime start,
        DateTime end,
        DateTimeOffset now)
    {
        builder.AppendLine("BEGIN:VEVENT");
        builder.AppendLine($"UID:{Guid.NewGuid():N}@wingman");
        builder.AppendLine($"SUMMARY:{Escape(summary)}");
        builder.AppendLine($"DESCRIPTION:{Escape(description)}");
        builder.AppendLine($"DTSTART;VALUE=DATE:{DateOnly.FromDateTime(start):yyyyMMdd}");
        builder.AppendLine($"DTEND;VALUE=DATE:{DateOnly.FromDateTime(end):yyyyMMdd}");
        builder.AppendLine($"DTSTAMP:{FormatUtc(now)}");
        builder.AppendLine("END:VEVENT");
    }

    private static string BuildDescription(IReadOnlyDictionary<string, object?> action)
    {
        var parts = new List<string>();
        var description = GetString(action, "description");
        if (!string.IsNullOrEmpty(description))
            parts.Add(description);

        var reference = GetString(action, "reference_from_meeting");
        if (!string.IsNullOrEmpty(reference))
            parts.Add($"Reference from meeting: \"{reference}\"");

        var candidate = GetString(action, "candidate_response");
        if (!string.IsNullOrEmpty(candidate))
            parts.Add($"Candidate said: \"{candidate}\"");

        var whyBetter = GetString(action, "why_better");
        if (!string.IsNullOrEmpty(whyBetter))
            parts.Add($"Why better: {whyBetter}");

        return string.Join("\\n\\n", parts);
    }

    private static bool TryParseDate(string? value, out DateOnly date)
    {
        date = default;
        return !string.IsNullOrWhiteSpace(value) && DateOnly.TryParse(value, out date);
    }

    private static string GetString(IReadOnlyDictionary<string, object?> dict, string key, string defaultValue = "")
        => dict.TryGetValue(key, out var value) && value is not null ? value.ToString() ?? defaultValue : defaultValue;

    private static string FormatUtc(DateTimeOffset value) => value.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'");

    private static string Escape(string value) =>
        value.Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").Replace("\n", "\\n");
}
