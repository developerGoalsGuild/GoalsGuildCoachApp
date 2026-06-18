namespace Coach.Audio;

public static class SckHelperLocator
{
    public static string? ResolveHelperPath()
    {
        if (!OperatingSystem.IsMacOS())
            return null;

        var baseDir = AppContext.BaseDirectory;
        var archSuffix = Environment.Is64BitProcess ? "arm64" : "x86_64";
        var names = new[]
        {
            Path.Combine(baseDir, "sck-audio-helper"),
            Path.Combine(baseDir, "native", "sck-audio-helper"),
            Path.Combine(baseDir, $"sck-audio-helper-{archSuffix}")
        };

        foreach (var path in names)
        {
            if (File.Exists(path))
                return path;
        }

        var devPath = FindDevHelper();
        return devPath;
    }

    private static string? FindDevHelper()
    {
        var dir = AppContext.BaseDirectory;
        for (var i = 0; i < 8; i++)
        {
            var candidate = Path.Combine(dir, "dist", "native", "macos", "sck-audio-helper-arm64");
            if (File.Exists(candidate))
                return candidate;
            candidate = Path.Combine(dir, "dist", "native", "macos", "sck-audio-helper-x86_64");
            if (File.Exists(candidate))
                return candidate;
            var parent = Directory.GetParent(dir);
            if (parent is null)
                break;
            dir = parent.FullName;
        }

        return null;
    }

    public static bool IsSupported()
    {
        if (!OperatingSystem.IsMacOS())
            return false;

        var version = Environment.OSVersion.Version;
        return version.Major >= 13 || (version.Major == 12 && version.Minor >= 3);
    }
}
