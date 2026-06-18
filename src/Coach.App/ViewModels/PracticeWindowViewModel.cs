using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Coach.App.I18n;

namespace Coach.App.ViewModels;

public sealed partial class PracticeWindowViewModel : ViewModelBase
{
    [ObservableProperty] private string _windowTitle = "";
    [ObservableProperty] private string _questionText = "";
    [ObservableProperty] private string _questionType = "behavioral";
    [ObservableProperty] private string _statusText = "";
    [ObservableProperty] private string _transcriptionText = "";
    [ObservableProperty] private string _progressText = "";
    [ObservableProperty] private string _recordLabel = "";
    [ObservableProperty] private string _submitLabel = "";
    [ObservableProperty] private string _skipLabel = "";
    [ObservableProperty] private string _endSessionLabel = "";
    [ObservableProperty] private bool _canRecord = true;
    [ObservableProperty] private bool _canSubmit;
    [ObservableProperty] private bool _isRecording;
    [ObservableProperty] private int _questionId;

    private int _plannedTotal;
    private int _pendingFollowups;

    public event Action? RecordStarted;
    public event Action? RecordStopped;
    public event Action? SubmitRequested;
    public event Action? SkipRequested;
    public event Action? EndSessionRequested;

    public override void RefreshStrings()
    {
        WindowTitle = T("practice_win_title");
        SkipLabel = T("practice_win_skip");
        EndSessionLabel = T("practice_win_end");
        SubmitLabel = T("practice_win_btn_submit");
        UpdateRecordLabel();
        UpdateProgressText();
    }

    partial void OnIsRecordingChanged(bool value) => UpdateRecordLabel();

    private void UpdateRecordLabel() =>
        RecordLabel = IsRecording ? T("practice_win_btn_stop") : T("practice_win_record");

    [RelayCommand]
    private void ToggleRecord()
    {
        if (IsRecording)
            RecordStopped?.Invoke();
        else
            RecordStarted?.Invoke();
    }

    [RelayCommand]
    private void Submit() => SubmitRequested?.Invoke();

    [RelayCommand]
    private void Skip() => SkipRequested?.Invoke();

    [RelayCommand]
    private void EndSession() => EndSessionRequested?.Invoke();

    public void SetQuestion(Dictionary<string, object?> question, int plannedTotal, int pendingFollowups)
    {
        QuestionId = question.TryGetValue("id", out var id) && int.TryParse(id?.ToString(), out var parsed) ? parsed : 0;
        QuestionText = question.GetValueOrDefault("question")?.ToString() ?? "";
        QuestionType = question.GetValueOrDefault("type")?.ToString()
            ?? question.GetValueOrDefault("question_type")?.ToString()
            ?? "behavioral";
        _plannedTotal = plannedTotal;
        _pendingFollowups = pendingFollowups;
        UpdateProgressText();
        TranscriptionText = "";
        CanSubmit = false;
        CanRecord = true;
        IsRecording = false;
        StatusText = T("practice_win_press_record");
    }

    private void UpdateProgressText()
    {
        ProgressText = _pendingFollowups > 0
            ? T("practice_progress_followups", QuestionId, _pendingFollowups)
            : T("practice_progress", QuestionId, _plannedTotal);
    }
}
