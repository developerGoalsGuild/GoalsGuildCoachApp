using Coach.App.I18n;

namespace Coach.App.Services;

public static class HelpContent
{
    public sealed record HelpSection(string Key, string Title, string Body);

    private static readonly (string Key, string TitleKey, string BodyKey)[] Topics =
    [
        ("dashboard", "nav_dashboard", "help_content_dashboard"),
        ("knowledge", "nav_knowledge", "help_content_knowledge"),
        ("history", "nav_history", "help_content_history"),
        ("review", "nav_review", "help_content_review"),
        ("practice", "nav_practice", "help_content_practice"),
        ("career", "nav_career", "help_content_career"),
        ("settings_manual", "help_title_settings", "help_content_settings_manual"),
        ("settings", "nav_settings", "help_content_settings"),
        ("license", "help_topic_license", "help_content_license")
    ];

    public static HelpSection? GetSection(string key, string? language = null)
    {
        var lang = language ?? Strings.CurrentLanguage;
        return GetSections(lang).FirstOrDefault(s => s.Key == key);
    }

    public static IReadOnlyList<HelpSection> GetSections(string? language = null)
    {
        var lang = language ?? Strings.CurrentLanguage;
        return Topics
            .Select(topic => new HelpSection(
                topic.Key,
                Strings.TForLanguage(topic.TitleKey, lang),
                Strings.TForLanguage(topic.BodyKey, lang)))
            .ToList();
    }
}
