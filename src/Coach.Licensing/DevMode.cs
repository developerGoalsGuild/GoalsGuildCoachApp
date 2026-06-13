using Coach.Core.Config;

namespace Coach.Licensing;

public static class DevMode
{
    private static Func<bool>? _packagedAppBinaryOverride;

    internal static void SetPackagedAppBinaryOverrideForTests(bool? isPackaged) =>
        _packagedAppBinaryOverride = isPackaged is null ? null : () => isPackaged.Value;

    public static bool IsDevMode(Settings settings)
    {
        if (!DevFlagEnabled(settings))
        {
            return false;
        }

        if (RunsAsPackagedAppBinary())
        {
            return false;
        }

        return true;
    }

    public static bool DevLicenseBypassActive(Settings? settings = null)
    {
        try
        {
            if (BuildFlavor.IsNoLicenseBuild())
            {
                return true;
            }

            settings ??= new Settings();
            var appDir = ResolveAppSupportDir(settings);
            if (string.IsNullOrWhiteSpace(settings.DataDir))
            {
                settings.DataDir = appDir;
            }

            return IsDevMode(settings);
        }
        catch
        {
            return false;
        }
    }

    private static bool DevFlagEnabled(Settings settings)
    {
        var envVal = Environment.GetEnvironmentVariable("GOALSGUILD_DEV_MODE");
        if (envVal is not null && !string.IsNullOrWhiteSpace(envVal))
        {
            return envVal.Trim().ToLowerInvariant() is "1" or "true" or "yes";
        }

        return settings.GoalsGuildDevMode;
    }

    private static bool RunsAsPackagedAppBinary()
    {
        if (_packagedAppBinaryOverride is not null)
        {
            return _packagedAppBinaryOverride();
        }

        var exe = (Environment.ProcessPath ?? AppContext.BaseDirectory).ToLowerInvariant();
        string[] packagedMarkers =
        [
            "goalsguild coach.app",
            "goalsguildcoach.app",
            "goalsguildcoach-no-license.app",
        ];

        return packagedMarkers.Any(marker => exe.Contains(marker, StringComparison.Ordinal));
    }

    private static string ResolveAppSupportDir(Settings settings) =>
        string.IsNullOrWhiteSpace(settings.DataDir)
            ? SettingsProvider.AppSupportDir
            : settings.DataDir;
}
