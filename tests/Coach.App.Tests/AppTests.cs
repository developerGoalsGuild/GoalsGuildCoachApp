using Coach.App;
using Coach.App.DeepLink;
using Coach.App.I18n;
using Coach.App.ViewModels;
using Coach.Audio;
using Coach.Core.Config;
using FluentAssertions;
using Xunit;

namespace Coach.App.Tests;

public class AppHostTests
{
    [Fact]
    public void BuildComponents_WiresCoreServices()
    {
        var settings = Settings.Load();
        settings.GoalsGuildDevMode = true;
        settings.EnsureDirs();

        using var temp = new TempDataDir(settings);
        var components = AppHost.BuildComponents(
            settings,
            captureFactory: _ => new CaptureSelection
            {
                Capture = new MockAudioCapture(),
                Source = CaptureSource.Demo,
                MicOnlyMode = true,
                ChannelCount = 1
            });

        components.EventBus.Should().NotBeNull();
        components.SessionManager.Should().NotBeNull();
        components.Pipeline.Should().NotBeNull();
        components.Orchestrator.Should().NotBeNull();
        components.LicenseService.Should().NotBeNull();
        components.Ingestor.Should().NotBeNull();
        components.CaptureSelection.Capture.Should().NotBeNull();
    }
}

public class DeepLinkHandlerTests
{
    [Fact]
    public void ParseActivationUrl_ExtractsGoalscoachParams()
    {
        var payload = DeepLinkHandler.ParseActivationUrl(
            "goalscoach://activate?email=test%40example.com&token=abc&key=LICENSE-1");

        payload.Should().NotBeNull();
        payload!["email"].Should().Be("test@example.com");
        payload["token"].Should().Be("abc");
        payload["license_key"].Should().Be("LICENSE-1");
    }

    [Fact]
    public void ParseActivationUrl_RejectsUnknownScheme()
    {
        DeepLinkHandler.ParseActivationUrl("https://example.com").Should().BeNull();
    }
}

public class DashboardViewModelTests
{
    [Fact]
    public void OnSessionStarted_EnablesEndCall()
    {
        var vm = new DashboardViewModel();
        vm.CanEnd.Should().BeFalse();
        vm.OnSessionStarted();
        vm.CanEnd.Should().BeTrue();
        vm.CanStart.Should().BeFalse();
        vm.EndSessionCommand.CanExecute(null).Should().BeTrue();
    }
}

public class SettingsViewModelTests
{
    [Fact]
    public void FromSettings_MapsCoreFields()
    {
        var s = Coach.Core.Config.Settings.Load();
        s.LlmProvider = "openai";
        s.WhisperModel = "base";
        var vm = SettingsViewModel.FromSettings(s);
        vm.LlmProvider.Should().Be("openai");
        vm.WhisperModel.Should().Be("base");
    }

    [Theory]
    [InlineData("native", false)]
    [InlineData("mic_only", false)]
    [InlineData("auto", false)]
    [InlineData("virtual", true)]
    public void ShowVirtualDeviceSettings_OnlyForMacVirtualMode(string mode, bool expectedOnMac)
    {
        var vm = new SettingsViewModel { AudioCaptureMode = mode };
        if (OperatingSystem.IsMacOS())
            vm.ShowVirtualDeviceSettings.Should().Be(expectedOnMac);
        else
            vm.ShowVirtualDeviceSettings.Should().BeFalse();
    }
}

public class DashboardViewModelExtraTests
{
    [Fact]
    public void AddTranscriptLine_AppendsEntry()
    {
        var vm = new DashboardViewModel();
        vm.AddTranscriptLine("Hello", "00:01", "me");
        vm.TranscriptLines.Should().HaveCount(1);
        vm.TranscriptLines[0].Text.Should().Be("Hello");
    }

    [Fact]
    public void RefreshStrings_PopulatesButtonLabels()
    {
        Strings.SetLanguage("en");
        var vm = new DashboardViewModel();
        vm.StartRecordingLabel.Should().BeEmpty();
        vm.RefreshStrings();
        vm.StartRecordingLabel.Should().Be(Strings.T("btn_start_recording"));
        vm.EndCallLabel.Should().Be(Strings.T("btn_end_call"));
    }
}

public class MainWindowViewModelTests
{
    [Fact]
    public void NavigateTo_SelectsRequestedPanel()
    {
        var vm = CreateMainViewModel();
        vm.NavigateTo("settings");
        vm.SelectedNavigationItem!.Key.Should().Be("settings");
        vm.ActivePanel.Should().BeSameAs(vm.Settings);
    }

    [Fact]
    public void RetranslateUi_UpdatesNavigationLabels()
    {
        Strings.SetLanguage("pt");
        var vm = CreateMainViewModel();
        vm.RetranslateUi();
        vm.NavigationItems[0].Label.Should().Be(Strings.T("nav_dashboard"));
        Strings.SetLanguage("en");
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

internal sealed class TempDataDir : IDisposable
{
    public TempDataDir(Settings settings)
    {
        Root = Path.Combine(Path.GetTempPath(), "coach-app-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
        settings.DataDir = Root;
        settings.SessionsDir = Path.Combine(Root, "sessions");
        settings.KnowledgeBaseDir = Path.Combine(Root, "knowledge");
        settings.ChromaDbDir = Path.Combine(Root, "chroma");
        settings.DocsDir = Path.Combine(Root, "docs");
        settings.EnsureDirs();
    }

    public string Root { get; }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(Root))
                Directory.Delete(Root, recursive: true);
        }
        catch
        {
        }
    }
}
