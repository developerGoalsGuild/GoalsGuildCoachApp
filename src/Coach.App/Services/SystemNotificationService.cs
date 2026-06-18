namespace Coach.App.Services;

public static class SystemNotificationService
{
    public static void Show(string title, string message)
    {
        if (string.IsNullOrWhiteSpace(title))
            return;

        message ??= "";
        try
        {
            if (OperatingSystem.IsMacOS())
            {
                var script =
                    $"display notification {EscapeAppleScript(message)} with title {EscapeAppleScript(title)}";
                using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "/usr/bin/osascript",
                    Arguments = $"-e '{script.Replace("'", "'\\''")}'",
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
                process?.WaitForExit(3000);
                return;
            }

            if (OperatingSystem.IsWindows())
            {
                var ps = "[Windows.UI.Notifications.ToastNotificationManager, Windows.UI.Notifications, ContentType = WindowsRuntime] > $null;" +
                         "$template = [Windows.UI.Notifications.ToastNotificationManager]::GetTemplateContent([Windows.UI.Notifications.ToastTemplateType]::ToastText02);" +
                         "$text = $template.GetElementsByTagName('text');" +
                         $"$text.Item(0).AppendChild($template.CreateTextNode('{EscapeXml(title)}')) | Out-Null;" +
                         $"$text.Item(1).AppendChild($template.CreateTextNode('{EscapeXml(message)}')) | Out-Null;" +
                         "$toast = [Windows.UI.Notifications.ToastNotification]::new($template);" +
                         "[Windows.UI.Notifications.ToastNotificationManager]::CreateToastNotifier('GoalsGuild Coach').Show($toast);";
                using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "powershell",
                    Arguments = $"-NoProfile -NonInteractive -Command \"{ps}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
                process?.WaitForExit(5000);
                return;
            }

            if (OperatingSystem.IsLinux())
            {
                using var process = System.Diagnostics.Process.Start("notify-send", [title, message]);
                process?.WaitForExit(3000);
            }
        }
        catch
        {
            if (OperatingSystem.IsWindows())
            {
                try
                {
                    using var fallback = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = "powershell",
                        Arguments = $"-NoProfile -NonInteractive -Command \"Add-Type -AssemblyName System.Windows.Forms; [System.Windows.Forms.MessageBox]::Show('{EscapeXml(message)}', '{EscapeXml(title)}')\"",
                        UseShellExecute = false,
                        CreateNoWindow = true
                    });
                    fallback?.WaitForExit(5000);
                }
                catch
                {
                }
            }
        }
    }

    private static string EscapeAppleScript(string value) =>
        $"\"{(value ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"")}\"";

    private static string EscapeXml(string value) =>
        (value ?? "").Replace("'", "''");
}
