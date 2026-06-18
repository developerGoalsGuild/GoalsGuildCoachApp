using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Coach.App.Services;

public static class AppAssets
{
    private static WindowIcon? _appIcon;
    private static Bitmap? _splashBanner;

    public static WindowIcon? AppIcon => _appIcon ??= LoadIcon("icon.png");

    public static WindowIcon? TrayIcon => LoadIcon("icon_tray.png") ?? AppIcon;

    public static Bitmap? SplashBanner => _splashBanner ??= LoadBitmap("splash_banner.png");

    private static WindowIcon? LoadIcon(string fileName)
    {
        try
        {
            var uri = new Uri($"avares://Coach.App/Assets/{fileName}");
            using var stream = AssetLoader.Open(uri);
            return new WindowIcon(stream);
        }
        catch
        {
            return null;
        }
    }

    private static Bitmap? LoadBitmap(string fileName)
    {
        try
        {
            var uri = new Uri($"avares://Coach.App/Assets/{fileName}");
            using var stream = AssetLoader.Open(uri);
            return new Bitmap(stream);
        }
        catch
        {
            return null;
        }
    }
}
