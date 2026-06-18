using Coach.App.ViewModels;

namespace Coach.App.Services;

public static class OverlaySuggestionParser
{
    private static readonly Dictionary<string, string> TypeIcons = new(StringComparer.OrdinalIgnoreCase)
    {
        ["question"] = "❓",
        ["reframe"] = "🔄",
        ["clarify"] = "💡",
        ["empathy"] = "🤝",
        ["structure"] = "📋",
        ["technical"] = "⚙️",
        ["behavioral"] = "👤",
        ["closing"] = "✅",
        ["highlight"] = "💬",
    };

    private static readonly Dictionary<string, string> UrgencyColors = new(StringComparer.OrdinalIgnoreCase)
    {
        ["high"] = "#f38ba8",
        ["medium"] = "#f9e2af",
        ["low"] = "#a6e3a1",
    };

    public static IReadOnlyList<OverlaySuggestionItem> ParseBatch(
        Dictionary<string, object?> payload,
        string? separatorLabel = null)
    {
        if (!payload.TryGetValue("suggestions", out var raw) || raw is not IEnumerable<object> list)
        {
            if (payload.TryGetValue("identified_question", out var question) && question is not null)
            {
                return
                [
                    new OverlaySuggestionItem("❓", question.ToString() ?? "", null, UrgencyColors["medium"], separatorLabel)
                ];
            }

            return [];
        }

        var items = new List<OverlaySuggestionItem>();
        var first = true;
        foreach (var entry in list)
        {
            if (entry is not Dictionary<string, object?> dict)
                continue;

            var main = dict.GetValueOrDefault("text")?.ToString()
                ?? dict.GetValueOrDefault("main_tip")?.ToString()
                ?? dict.GetValueOrDefault("suggestion")?.ToString()
                ?? "";
            if (string.IsNullOrWhiteSpace(main))
                continue;

            var type = dict.GetValueOrDefault("type")?.ToString() ?? "highlight";
            var urgency = dict.GetValueOrDefault("urgency")?.ToString() ?? "medium";
            var action = dict.GetValueOrDefault("action")?.ToString()
                ?? dict.GetValueOrDefault("action_step")?.ToString();
            var icon = TypeIcons.GetValueOrDefault(type, "💬");
            var color = UrgencyColors.GetValueOrDefault(urgency.ToLowerInvariant(), UrgencyColors["low"]);
            items.Add(new OverlaySuggestionItem(
                icon,
                main.Trim(),
                string.IsNullOrWhiteSpace(action) ? null : action.Trim(),
                color,
                first ? separatorLabel : null));
            first = false;
        }

        return items;
    }

    public static string FormatForDashboard(OverlaySuggestionItem item) =>
        item.HasAction ? $"{item.MainText}\n→ {item.ActionText}" : item.MainText;
}
