using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Coach.App.I18n;

namespace Coach.App.ViewModels;

public sealed partial class NavItemViewModel : ObservableObject
{
    public NavItemViewModel(string key, string icon, string labelKey)
    {
        Key = key;
        Icon = icon;
        LabelKey = labelKey;
        Label = Strings.T(labelKey);
    }

    public string Key { get; }
    public string Icon { get; }
    public string LabelKey { get; }

    [ObservableProperty]
    private string _label;

    public void RefreshLabel() => Label = Strings.T(LabelKey);
}

public sealed partial class TranscriptLineViewModel : ObservableObject
{
    [ObservableProperty] private string _timestamp = "";
    [ObservableProperty] private string _speaker = "";
    [ObservableProperty] private string _text = "";
    [ObservableProperty] private string _speakerColor = "#0A84FF";
}

public sealed partial class DashboardViewModel : ViewModelBase
{
    public override string? PanelHelpTopic => "dashboard";
    [ObservableProperty] private bool _isLive;
    [ObservableProperty] private bool _isTranscribing;
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartSessionCommand))]
    private bool _canStart = true;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(EndSessionCommand))]
    private bool _canEnd;
    [ObservableProperty] private bool _speakerSwap;
    [ObservableProperty] private int _ragCount;
    [ObservableProperty] private double _micLevel;
    [ObservableProperty] private double _systemLevel;
    [ObservableProperty] private string _statusText = "";
    [ObservableProperty] private string _engagementSummary = "";
    [ObservableProperty] private string _liveBannerText = "";
    [ObservableProperty] private string _transcribingText = "";
    [ObservableProperty] private string _audioLevelsLabel = "";
    [ObservableProperty] private string _streakLabel = "";
    [ObservableProperty] private string _streakSubLabel = "";
    [ObservableProperty] private string _thisWeekLabel = "";
    [ObservableProperty] private string _sessionsSubLabel = "";
    [ObservableProperty] private string _openActionsLabel = "";
    [ObservableProperty] private string _openActionsSubLabel = "";
    [ObservableProperty] private string _coachingFocusLabel = "";
    [ObservableProperty] private string _transcriptHeader = "";
    [ObservableProperty] private string _liveTipsHeader = "";
    [ObservableProperty] private string _startRecordingLabel = "";
    [ObservableProperty] private string _endCallLabel = "";
    [ObservableProperty] private string _invertSpeakersLabel = "";
    [ObservableProperty] private string _sessionTitleWatermark = "";
    [ObservableProperty] private string _exportWeeklyDigestLabel = "";
    [ObservableProperty] private int _streakDays;
    [ObservableProperty] private int _sessionsThisWeek;
    [ObservableProperty] private int _weeklyGoal = 3;
    [ObservableProperty] private int _openActions;
    [ObservableProperty] private string _primaryFocus = "—";
    [ObservableProperty] private string _secondaryFocus = "";
    [ObservableProperty] private string _currentTip = "";
    [ObservableProperty] private string _sessionTitle = "";
    [ObservableProperty] private string _panelTitle = "";

    public ObservableCollection<TranscriptLineViewModel> TranscriptLines { get; } = new();
    public ObservableCollection<string> TipsHistory { get; } = new();

    public event Action<string>? StartSessionRequested;
    public event Action? EndSessionRequested;
    public event Action<bool>? SpeakerSwapRequested;
    public event Action? ExportWeeklyDigestRequested;

    [RelayCommand]
    private void ExportWeeklyDigest() => ExportWeeklyDigestRequested?.Invoke();

    [RelayCommand(CanExecute = nameof(CanStart))]
    private void StartSession()
    {
        if (string.IsNullOrWhiteSpace(SessionTitle))
            SessionTitle = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        StartSessionRequested?.Invoke(SessionTitle.Trim());
    }

    [RelayCommand(CanExecute = nameof(CanEnd))]
    private void EndSession() => EndSessionRequested?.Invoke();

    [RelayCommand]
    private void ToggleSpeakerSwap()
    {
        SpeakerSwap = !SpeakerSwap;
        SpeakerSwapRequested?.Invoke(SpeakerSwap);
    }

    public void OnSessionStarted()
    {
        IsLive = true;
        CanStart = false;
        CanEnd = true;
        IsTranscribing = true;
        TranscriptLines.Clear();
        TipsHistory.Clear();
    }

    public void OnSessionEnded()
    {
        IsLive = false;
        CanStart = true;
        CanEnd = false;
        IsTranscribing = false;
    }

    public void AddTranscriptLine(string text, string timestamp, string speaker)
    {
        var isMe = speaker.Contains("me", StringComparison.OrdinalIgnoreCase);
        TranscriptLines.Add(new TranscriptLineViewModel
        {
            Timestamp = timestamp,
            Speaker = speaker,
            Text = text,
            SpeakerColor = isMe ? "#0A84FF" : "#30D158"
        });
    }

    public void AddTip(string tip)
    {
        if (string.IsNullOrWhiteSpace(tip))
            return;
        CurrentTip = tip;
        TipsHistory.Insert(0, tip);
        while (TipsHistory.Count > 12)
            TipsHistory.RemoveAt(TipsHistory.Count - 1);
    }

    public void UpdateEngagement(Coach.Core.Engagement.EngagementSnapshot snapshot)
    {
        StreakDays = snapshot.Streak;
        SessionsThisWeek = snapshot.SessionsThisWeek;
        WeeklyGoal = snapshot.WeeklyGoal;
        OpenActions = snapshot.OpenActions;
        PrimaryFocus = snapshot.PrimaryFocus ?? "—";
        SecondaryFocus = snapshot.SecondaryFocus ?? "";
        EngagementSummary = $"Streak {snapshot.Streak}d · {snapshot.SessionsThisWeek}/{snapshot.WeeklyGoal} this week";
    }

    public override void RefreshStrings()
    {
        base.RefreshStrings();
        LiveBannerText = T("dashboard_live_banner");
        TranscribingText = T("dashboard_transcribing");
        AudioLevelsLabel = T("dashboard_audio_levels");
        StreakLabel = T("dashboard_streak");
        StreakSubLabel = T("dashboard_streak_sub");
        ThisWeekLabel = T("dashboard_this_week");
        SessionsSubLabel = T("dashboard_sessions_sub");
        OpenActionsLabel = T("dashboard_open_actions");
        OpenActionsSubLabel = T("dashboard_open_actions_sub");
        CoachingFocusLabel = T("dashboard_coaching_focus");
        TranscriptHeader = T("dashboard_transcript_hdr");
        LiveTipsHeader = T("dashboard_live_tips");
        StartRecordingLabel = T("btn_start_recording");
        EndCallLabel = T("btn_end_call");
        InvertSpeakersLabel = T("btn_invert_speakers");
        SessionTitleWatermark = T("start_title_watermark");
        ExportWeeklyDigestLabel = T("dashboard_export_weekly_digest");
        PanelTitle = T("dashboard_title");
        StatusText = T("dashboard_rag_count", RagCount);
        EngagementSummary = T("dashboard_engagement_hdr");
    }
}
