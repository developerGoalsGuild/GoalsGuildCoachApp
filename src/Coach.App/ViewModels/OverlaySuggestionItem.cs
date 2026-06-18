namespace Coach.App.ViewModels;

public sealed class OverlaySuggestionItem
{
    public OverlaySuggestionItem(
        string icon,
        string mainText,
        string? actionText,
        string urgencyColor,
        string? separatorLabel = null)
    {
        Icon = icon;
        MainText = mainText;
        ActionText = actionText;
        UrgencyColor = urgencyColor;
        SeparatorLabel = separatorLabel;
    }

    public string Icon { get; }
    public string MainText { get; }
    public string? ActionText { get; }
    public string UrgencyColor { get; }
    public string? SeparatorLabel { get; }
    public bool HasAction => !string.IsNullOrWhiteSpace(ActionText);
    public bool HasSeparator => !string.IsNullOrWhiteSpace(SeparatorLabel);
    public string DisplayText => $"{Icon}  {MainText}";
    public string? ActionDisplay => HasAction ? $"→ {ActionText}" : null;
}
