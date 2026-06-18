using Avalonia.Controls;
using Coach.App.I18n;
using Coach.App.Views;

namespace Coach.App.Services;

public static class PanelHelpService
{
    public static async Task ShowAsync(Window? owner, string topicKey)
    {
        var section = HelpContent.GetSection(topicKey);
        if (section is null)
            return;

        var title = Strings.T(HelpTitleKey(topicKey));
        var dialog = new HelpDialog(title, section.Body);
        if (owner is not null)
            await dialog.ShowDialog(owner);
        else
            dialog.Show();
    }

    private static string HelpTitleKey(string topicKey) => topicKey switch
    {
        "settings_manual" => "help_title_settings",
        _ => $"help_title_{topicKey}"
    };
}
