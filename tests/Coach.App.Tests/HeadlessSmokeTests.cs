using Avalonia;
using Avalonia.Headless;
using Coach.App.Services;
using Coach.App.ViewModels;
using Coach.App.Views;
using FluentAssertions;
using Xunit;

namespace Coach.App.Tests;

public class HeadlessSmokeTests
{
    static HeadlessSmokeTests()
    {
        AppBuilder.Configure<App>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions())
            .SetupWithoutStarting();
    }

    [Fact]
    public void MainWindow_CreatesWithViewModel()
    {
        var vm = CreateMainViewModel();
        var window = new MainWindow { DataContext = vm };
        window.Show();
        window.Width.Should().BeGreaterThan(100);
    }

    [Fact]
    public void OverlayWindow_CreatesHeadless()
    {
        var overlay = new OverlayWindow { DataContext = new OverlayViewModel() };
        overlay.Show();
        overlay.IsVisible.Should().BeFalse();
    }

    [Fact]
    public void OnboardingWindow_CreatesHeadless()
    {
        var window = new OnboardingWindow { DataContext = new OnboardingViewModel() };
        window.Show();
        window.IsVisible.Should().BeTrue();
    }

    private static MainWindowViewModel CreateMainViewModel()
    {
        var relay = new Coach.App.Services.UiEventRelay();
        var tray = new Coach.App.Services.TrayIconService();
        var help = new HelpViewModel();
        help.RefreshStrings();
        return new MainWindowViewModel(
            new DashboardViewModel(),
            new KnowledgeViewModel(),
            new HistoryViewModel(),
            new ReviewViewModel(),
            new PracticeViewModel(),
            new CareerViewModel(),
            new SettingsViewModel(),
            help,
            relay,
            tray);
    }
}
