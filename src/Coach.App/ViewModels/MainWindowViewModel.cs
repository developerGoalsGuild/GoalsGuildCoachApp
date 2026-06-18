using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Coach.App.I18n;
using Coach.App.Services;

namespace Coach.App.ViewModels;

public sealed partial class MainWindowViewModel : ViewModelBase
{
    public MainWindowViewModel(
        DashboardViewModel dashboard,
        KnowledgeViewModel knowledge,
        HistoryViewModel history,
        ReviewViewModel review,
        PracticeViewModel practice,
        CareerViewModel career,
        SettingsViewModel settings,
        HelpViewModel help,
        UiEventRelay relay,
        TrayIconService tray)
    {
        Dashboard = dashboard;
        Knowledge = knowledge;
        History = history;
        Review = review;
        Practice = practice;
        Career = career;
        Settings = settings;
        Help = help;

        NavigationItems = new ObservableCollection<NavItemViewModel>
        {
            new("dashboard", "🎙", "nav_dashboard"),
            new("knowledge", "📚", "nav_knowledge"),
            new("history", "🗂", "nav_history"),
            new("review", "📋", "nav_review"),
            new("practice", "🎓", "nav_practice"),
            new("career", "💼", "nav_career"),
            new("settings", "⚙️", "nav_settings"),
            new("help", "❓", "nav_help")
        };

        SelectedNavigationItem = NavigationItems[0];
        ActivePanel = Dashboard;
        StatusLabel = T("status_idle");

        relay.SessionStarted += _ => OnSessionStarted();
        relay.SessionEnded += _ => OnSessionEnded();
        relay.StatusChanged += OnStatusChanged;
        relay.FeedbackReady += _ => NavigateTo("review");

        tray.StartSessionRequested += () => Dashboard.StartSessionCommand.Execute(null);
        tray.EndSessionRequested += () => Dashboard.EndSessionCommand.Execute(null);
        tray.ShowWindowRequested += () => ToggleWindowRequested?.Invoke();
        tray.QuitRequested += () => QuitRequested?.Invoke();
    }

    public DashboardViewModel Dashboard { get; }
    public KnowledgeViewModel Knowledge { get; }
    public HistoryViewModel History { get; }
    public ReviewViewModel Review { get; }
    public PracticeViewModel Practice { get; }
    public CareerViewModel Career { get; }
    public SettingsViewModel Settings { get; }
    public HelpViewModel Help { get; }

    public ObservableCollection<NavItemViewModel> NavigationItems { get; }

    [ObservableProperty] private NavItemViewModel? _selectedNavigationItem;
    [ObservableProperty] private string _windowTitle = Strings.T("app_name");
    [ObservableProperty] private string _statusLabel;
    [ObservableProperty] private IBrush _statusBrush = new SolidColorBrush(Color.Parse("#8E8E93"));
    [ObservableProperty] private string _timerText = "";
    [ObservableProperty] private object? _activePanel;
    [ObservableProperty] private int _selectedPanelIndex;

    private string _statusState = "idle";
    private int _elapsedSeconds;
    private System.Timers.Timer? _timer;

    public event Action? ToggleWindowRequested;
    public event Action? QuitRequested;
    public event Action? HistoryPanelActivated;

    partial void OnSelectedNavigationItemChanged(NavItemViewModel? value)
    {
        if (value is null)
            return;
        var index = NavigationItems.ToList().FindIndex(n => n.Key == value.Key);
        if (index >= 0)
        {
            SelectedPanelIndex = index;
            ActivePanel = index switch
            {
                0 => Dashboard,
                1 => Knowledge,
                2 => History,
                3 => Review,
                4 => Practice,
                5 => Career,
                6 => Settings,
                7 => Help,
                _ => Dashboard
            };

            if (value.Key == "history")
                HistoryPanelActivated?.Invoke();
        }
    }

    public void NavigateTo(string key)
    {
        var item = NavigationItems.FirstOrDefault(n => n.Key == key);
        if (item is not null)
            SelectedNavigationItem = item;
    }

    private void OnSessionStarted()
    {
        _elapsedSeconds = 0;
        SetStatusState("live");
        _timer ??= new System.Timers.Timer(1000);
        _timer.Elapsed -= OnTimerTick;
        _timer.Elapsed += OnTimerTick;
        _timer.Start();
        Dashboard.OnSessionStarted();
    }

    private void OnSessionEnded()
    {
        _timer?.Stop();
        SetStatusState("processing");
        TimerText = "";
        Dashboard.OnSessionEnded();
        NavigateTo("review");
    }

    /// <summary>Called when the user ends a call — updates chrome immediately, before post-call agents finish.</summary>
    public void NotifySessionEnded() => OnSessionEnded();

    private void OnStatusChanged(string status, string _, double bh, double mic)
    {
        Dashboard.MicLevel = mic;
        Dashboard.SystemLevel = bh;
        if (status == "postcall_ready" && _statusState != "live")
            SetStatusState("idle");
    }

    private void OnTimerTick(object? sender, System.Timers.ElapsedEventArgs e)
    {
        _elapsedSeconds++;
        var m = _elapsedSeconds / 60;
        var s = _elapsedSeconds % 60;
        var text = $"{m:00}:{s:00}";
        UiThread.Post(() => TimerText = text);
    }

    private void SetStatusState(string state)
    {
        _statusState = state;
        (StatusLabel, StatusBrush) = state switch
        {
            "live" => (T("status_live"), new SolidColorBrush(Color.Parse("#FF453A"))),
            "processing" => (T("status_processing"), new SolidColorBrush(Color.Parse("#FF9F0A"))),
            _ => (T("status_idle"), new SolidColorBrush(Color.Parse("#8E8E93")))
        };
    }

    public void RetranslateUi()
    {
        WindowTitle = T("app_name");
        foreach (var item in NavigationItems)
            item.RefreshLabel();
        SetStatusState(_statusState);
        Dashboard.RefreshStrings();
        Knowledge.RefreshStrings();
        History.RefreshStrings();
        Review.RefreshStrings();
        Practice.RefreshStrings();
        Career.RefreshStrings();
        Settings.RefreshStrings();
        Help.RefreshStrings();
        NativeApplicationMenu.Refresh();
    }
}
