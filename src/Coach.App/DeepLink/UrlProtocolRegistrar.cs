using Microsoft.Win32;

namespace Coach.App.DeepLink;

public static class UrlProtocolRegistrar
{
    public const string Protocol = DeepLinkHandler.ActivationScheme;

    public static bool Register()
    {
        if (OperatingSystem.IsWindows())
            return RegisterWindows();
        return true;
    }

    private static bool RegisterWindows()
    {
        var exe = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exe) || !File.Exists(exe))
            return false;

        if (exe.EndsWith("dotnet.exe", StringComparison.OrdinalIgnoreCase) ||
            exe.EndsWith("dotnet", StringComparison.OrdinalIgnoreCase))
            return false;

        try
        {
            var protocolKey = $@"Software\Classes\{Protocol}";
            using (var key = Registry.CurrentUser.CreateSubKey(protocolKey))
            {
                key?.SetValue("", "URL:GoalsGuild Coach");
                key?.SetValue("URL Protocol", "");
            }

            using (var iconKey = Registry.CurrentUser.CreateSubKey($@"{protocolKey}\DefaultIcon"))
                iconKey?.SetValue("", $"\"{exe}\",0");

            using (var commandKey = Registry.CurrentUser.CreateSubKey($@"{protocolKey}\shell\open\command"))
                commandKey?.SetValue("", $"\"{exe}\" \"%1\"");

            return true;
        }
        catch
        {
            return false;
        }
    }
}
