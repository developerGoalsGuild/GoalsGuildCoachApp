namespace Coach.Core.Utils;

public enum PlatformId
{
    Windows,
    MacOS,
    Linux,
    Other
}

public static class PlatformInfo
{
    public static bool IsWindows() => OperatingSystem.IsWindows();

    public static bool IsMacOS() => OperatingSystem.IsMacOS();

    public static bool IsLinux() => OperatingSystem.IsLinux();

    public static PlatformId PlatformId
    {
        get
        {
            if (IsWindows())
                return Utils.PlatformId.Windows;
            if (IsMacOS())
                return Utils.PlatformId.MacOS;
            if (IsLinux())
                return Utils.PlatformId.Linux;
            return Utils.PlatformId.Other;
        }
    }
}
