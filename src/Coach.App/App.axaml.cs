using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Coach.App.I18n;
using Coach.App.Views;
using Coach.Core.Config;

namespace Coach.App;

public partial class App : Application
{
    public static ApplicationCoordinator? Coordinator { get; private set; }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override async void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            SettingsProvider.ResetForTests();
            var settings = SettingsProvider.GetSettings();
            Strings.SetLanguage(settings.UiLanguage);

            var components = AppHost.BuildComponents(settings);
            Coordinator = new ApplicationCoordinator(components);
            await Coordinator.InitializeAsync();

            var mainWindow = new MainWindow
            {
                DataContext = Coordinator.MainViewModel
            };

            var overlay = new OverlayWindow
            {
                DataContext = Coordinator.OverlayViewModel
            };
            overlay.Show();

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
            mainWindow.Show();

            if (Coordinator.ShouldShowOnboarding())
            {
                var activation = Coordinator.DeepLink.ConsumePendingActivation();
                var onboarding = new OnboardingWindow
                {
                    DataContext = Coordinator.OnboardingViewModel
                };
                if (activation.Count > 0)
                    Coordinator.OnboardingViewModel.ApplyActivation(activation);
                onboarding.Closed += (_, _) => Coordinator.CompleteOnboarding();
                onboarding.Show();
            }
        }

        base.OnFrameworkInitializationCompleted();
    }
}
