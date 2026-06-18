using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Coach.App.I18n;

namespace Coach.App.Services;

public static class NativeApplicationMenu
{
    private static IClassicDesktopStyleApplicationLifetime? _desktop;
    private static ApplicationCoordinator? _coordinator;
    private static NativeMenuItem? _aboutItem;
    private static NativeMenuItem? _settingsItem;
    private static NativeMenuItem? _dockShowItem;
    private static NativeMenuItem? _dockStartItem;
    private static NativeMenuItem? _dockEndItem;

    public static void Install(
        ApplicationCoordinator coordinator,
        IClassicDesktopStyleApplicationLifetime desktop)
    {
        _coordinator = coordinator;
        _desktop = desktop;

        if (Application.Current is not null)
            Application.Current.Name = Strings.T("app_name");

        _aboutItem = new NativeMenuItem();
        _aboutItem.Click += (_, _) => ShowAbout();
        _settingsItem = new NativeMenuItem
        {
            Gesture = new KeyGesture(Key.OemComma, KeyModifiers.Meta)
        };
        _settingsItem.Click += (_, _) => OpenSettings();

        var appMenu = new NativeMenu();
        appMenu.Items.Add(_aboutItem);
        appMenu.Items.Add(new NativeMenuItemSeparator());
        appMenu.Items.Add(_settingsItem);

        if (Application.Current is not null)
            NativeMenu.SetMenu(Application.Current, appMenu);

        _dockShowItem = new NativeMenuItem();
        _dockShowItem.Click += (_, _) => ShowMainWindow();
        _dockStartItem = new NativeMenuItem();
        _dockStartItem.Click += (_, _) => _coordinator.Tray.RequestStart();
        _dockEndItem = new NativeMenuItem();
        _dockEndItem.Click += (_, _) => _coordinator.Tray.RequestEnd();

        var dockMenu = new NativeMenu();
        dockMenu.Items.Add(_dockShowItem);
        dockMenu.Items.Add(new NativeMenuItemSeparator());
        dockMenu.Items.Add(_dockStartItem);
        dockMenu.Items.Add(_dockEndItem);

        if (Application.Current is not null)
            NativeDock.SetMenu(Application.Current, dockMenu);

        Refresh();
    }

    public static void Refresh()
    {
        if (Application.Current is not null)
            Application.Current.Name = Strings.T("app_name");

        if (_aboutItem is not null)
            _aboutItem.Header = Strings.T("menu_about");
        if (_settingsItem is not null)
            _settingsItem.Header = Strings.T("menu_settings");
        if (_dockShowItem is not null)
            _dockShowItem.Header = Strings.T("tray_show");
        if (_dockStartItem is not null)
            _dockStartItem.Header = Strings.T("tray_start");
        if (_dockEndItem is not null)
            _dockEndItem.Header = Strings.T("tray_end");
    }

    private static void OpenSettings()
    {
        if (_coordinator is null)
            return;

        _coordinator.MainViewModel.NavigateTo("settings");
        ShowMainWindow();
    }

    private static void ShowMainWindow()
    {
        if (_desktop?.MainWindow is not { } window)
            return;

        window.Show();
        window.Activate();
    }

    private static void ShowAbout()
    {
        if (_desktop?.MainWindow is not { } owner)
            return;

        var version = typeof(Coach.App.App).Assembly.GetName().Version;
        var versionText = version is null ? "" : $"{version.Major}.{version.Minor}.{version.Build}";

        var content = new StackPanel
        {
            Margin = new Thickness(24),
            Spacing = 10,
            HorizontalAlignment = HorizontalAlignment.Center,
            Children =
            {
                new TextBlock
                {
                    Text = Strings.T("app_name"),
                    FontSize = 20,
                    FontWeight = FontWeight.Bold,
                    HorizontalAlignment = HorizontalAlignment.Center
                },
                new TextBlock
                {
                    Text = Strings.T("app_tagline"),
                    Foreground = Brushes.Gray,
                    TextWrapping = TextWrapping.Wrap,
                    TextAlignment = TextAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center
                }
            }
        };

        if (AppAssets.SplashBanner is { } banner)
        {
            content.Children.Insert(0, new Image
            {
                Source = banner,
                MaxWidth = 320,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 4)
            });
        }

        if (!string.IsNullOrWhiteSpace(versionText))
        {
            content.Children.Add(new TextBlock
            {
                Text = $"Version {versionText}",
                Foreground = Brushes.Gray,
                FontSize = 12,
                HorizontalAlignment = HorizontalAlignment.Center
            });
        }

        var dialog = new Window
        {
            Title = Strings.T("menu_about"),
            Icon = AppAssets.AppIcon,
            Width = 420,
            Height = AppAssets.SplashBanner is null ? 220 : 360,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = content
        };

        _ = dialog.ShowDialog(owner);
    }
}
