using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Coach.App.I18n;
using Coach.App.Services;
using Coach.App.Views;
using Coach.Core.Config;

namespace Coach.App;

public partial class App : Application
{
    public static ApplicationCoordinator? Coordinator { get; private set; }
    private NativeTrayHost? _trayHost;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        base.OnFrameworkInitializationCompleted();

        if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
            return;

        var splash = new SplashWindow();
        splash.Show();
        _ = StartupAsync(desktop, splash);
    }

    private async Task StartupAsync(IClassicDesktopStyleApplicationLifetime desktop, SplashWindow splash)
    {
        try
        {
            var settings = SettingsProvider.GetSettings();
            Strings.SetLanguage(settings.UiLanguage);
            splash.LoadingText.Text = Strings.T("splash_loading");

            var components = await Task.Run(() => AppHost.BuildComponents(settings)).ConfigureAwait(true);
            Coordinator = new ApplicationCoordinator(components);

            var mainWindow = new MainWindow
            {
                DataContext = Coordinator.MainViewModel,
                Icon = AppAssets.AppIcon,
                ShowInTaskbar = true
            };

            var overlay = new OverlayWindow
            {
                DataContext = Coordinator.OverlayViewModel
            };
            Coordinator.AttachOverlay(overlay);

            Coordinator.MainViewModel.ToggleWindowRequested += () =>
            {
                if (mainWindow.IsVisible)
                    mainWindow.Hide();
                else
                {
                    mainWindow.Show();
                    mainWindow.Activate();
                }
            };
            Coordinator.MainViewModel.QuitRequested += () => desktop.Shutdown();

            desktop.MainWindow = mainWindow;
            Coordinator.AttachMainVisual(mainWindow);

            _trayHost = new NativeTrayHost(Coordinator.Tray);
            _trayHost.Attach();
            NativeApplicationMenu.Install(Coordinator, desktop);

            splash.Close();

            mainWindow.Show();
            mainWindow.Activate();

            if (Coordinator.ShouldShowOnboarding())
            {
                var activation = Coordinator.DeepLink.ConsumePendingActivation();
                var onboarding = new OnboardingWindow
                {
                    DataContext = Coordinator.OnboardingViewModel,
                    Icon = AppAssets.AppIcon
                };
                if (activation.Count > 0)
                    Coordinator.OnboardingViewModel.ApplyActivation(activation);
                onboarding.Closed += (_, _) => Coordinator.CompleteOnboarding();
                onboarding.Show();
            }

            await InitializeCoordinatorSafeAsync(Coordinator).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            splash.Close();
            CrashLogger.Log(ex, "StartupAsync");
            ShowFatalError(desktop, ex);
        }
    }

    private static async Task InitializeCoordinatorSafeAsync(ApplicationCoordinator coordinator)
    {
        try
        {
            await coordinator.InitializeAsync().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            CrashLogger.Log(ex, "InitializeAsync");
            UiThread.Post(() =>
                coordinator.Tray.Notify("Startup warning", ex.Message));
        }
    }

    private static void ShowFatalError(IClassicDesktopStyleApplicationLifetime desktop, Exception ex)
    {
        try
        {
            var dialog = new Window
            {
                Title = "GoalsGuild Coach — startup error",
                Width = 520,
                Height = 260,
                Icon = AppAssets.AppIcon,
                Content = new ScrollViewer
                {
                    Content = new TextBlock
                    {
                        Text = $"The app could not start.\n\n{ex.Message}\n\nDetails were written to coach-crash.log in Application Support.",
                        TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                        Margin = new Thickness(16)
                    }
                }
            };
            dialog.Closed += (_, _) => desktop.Shutdown();
            desktop.MainWindow = dialog;
            dialog.Show();
        }
        catch
        {
            desktop.Shutdown();
        }
    }
}
