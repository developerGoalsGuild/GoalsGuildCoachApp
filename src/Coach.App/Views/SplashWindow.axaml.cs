using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Coach.App.I18n;
using Coach.App.Services;

namespace Coach.App.Views;

public partial class SplashWindow : Window
{
    public SplashWindow()
    {
        InitializeComponent();
        Icon = AppAssets.AppIcon;
        LoadingText.Text = Strings.T("splash_loading");

        if (AppAssets.SplashBanner is { } banner)
        {
            BannerImage.Source = banner;
            Width = Math.Min(640, banner.PixelSize.Width) + 2;
            Height = banner.PixelSize.Height * (Width / banner.PixelSize.Width) + 52;
        }
        else if (AppAssets.AppIcon is not null)
        {
            BannerImage.MaxWidth = 320;
            BannerImage.MaxHeight = 320;
            Width = 340;
            Height = 400;
        }
    }
}
