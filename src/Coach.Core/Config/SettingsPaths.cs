using Coach.Core.Utils;

namespace Coach.Core.Config;

public static class SettingsPaths
{
    public static string ComputeAppSupportDirectory()
    {
        if (PlatformInfo.IsMacOS())
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "Library", "Application Support", "com.goalsguild");

        if (PlatformInfo.IsWindows())
        {
            var appData = Environment.GetEnvironmentVariable("APPDATA");
            var baseDir = string.IsNullOrWhiteSpace(appData)
                ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
                : appData;
            return Path.Combine(baseDir, "GoalsGuild Coach");
        }

        var xdg = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        if (!string.IsNullOrWhiteSpace(xdg))
            return Path.Combine(xdg, "wingman");

        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".local", "share", "wingman");
    }

    public static string ComputeOldAppSupportDirectory(string appSupportDir)
    {
        if (PlatformInfo.IsMacOS())
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "Library", "Application Support", "com.getwingman");
        }

        return appSupportDir;
    }

    public static string DefaultSystemAudioDeviceName()
        => PlatformInfo.IsWindows() ? "VoiceMeeter Output" : "BlackHole 2ch";

    public static string ResolveEnvFilePath(string appSupportDir, string? repoRoot = null)
    {
        var cwdEnv = Path.Combine(Directory.GetCurrentDirectory(), ".env");
        if (File.Exists(cwdEnv))
            return cwdEnv;

        if (!string.IsNullOrWhiteSpace(repoRoot))
        {
            var repoEnv = Path.Combine(repoRoot, ".env");
            if (File.Exists(repoEnv))
                return repoEnv;
        }

        return Path.Combine(appSupportDir, ".env");
    }

    public static void LoadDotEnvIntoEnvironment(string envFilePath)
    {
        if (!File.Exists(envFilePath))
            return;

        foreach (var line in File.ReadAllLines(envFilePath))
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith('#'))
                continue;

            var eq = trimmed.IndexOf('=');
            if (eq <= 0)
                continue;

            var key = trimmed[..eq].Trim();
            var value = trimmed[(eq + 1)..].Trim();
            if (Environment.GetEnvironmentVariable(key) is null)
                Environment.SetEnvironmentVariable(key, value);
        }
    }
}
