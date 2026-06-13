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
}

public sealed partial class DashboardViewModel : ViewModelBase
{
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
    [ObservableProperty] private string _currentTip = "";
    [ObservableProperty] private string _sessionTitle = "";

    public ObservableCollection<TranscriptLineViewModel> TranscriptLines { get; } = new();
    public ObservableCollection<string> TipsHistory { get; } = new();

    public event Action<string>? StartSessionRequested;
    public event Action? EndSessionRequested;
    public event Action<bool>? SpeakerSwapRequested;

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
        TranscriptLines.Add(new TranscriptLineViewModel
        {
            Timestamp = timestamp,
            Speaker = speaker,
            Text = text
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

    public override void RefreshStrings()
    {
        StatusText = T("dashboard_rag_count", RagCount);
        EngagementSummary = T("dashboard_engagement_hdr");
    }
}
