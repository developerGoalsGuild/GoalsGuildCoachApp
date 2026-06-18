using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Coach.Core.Engagement;
using Coach.Core.History;

using Coach.App.I18n;
using Coach.App.Services;

namespace Coach.App.ViewModels;

public sealed partial class KnowledgeDocumentViewModel : ObservableObject
{
    [ObservableProperty] private string _docId = "";
    [ObservableProperty] private string _filename = "";
    [ObservableProperty] private string _type = "";
    [ObservableProperty] private int _chunks;
}

public sealed partial class KnowledgeViewModel : ViewModelBase
{
    public override string? PanelHelpTopic => "knowledge";
    [ObservableProperty] private string _selectedPath = "";
    [ObservableProperty] private string _statusMessage = "";
    [ObservableProperty] private string _panelTitle = "";
    [ObservableProperty] private string _subtitle = "";
    [ObservableProperty] private string _browseLabel = "";
    [ObservableProperty] private string _ingestLabel = "";
    [ObservableProperty] private string _refreshLabel = "";
    [ObservableProperty] private string _pathWatermark = "";
    [ObservableProperty] private string _deleteLabel = "";

    public ObservableCollection<KnowledgeDocumentViewModel> Documents { get; } = new();

    public event Action<string>? IngestRequested;
    public event Action? BrowseRequested;
    public event Action<string>? DeleteRequested;

    [RelayCommand]
    private void Browse() => BrowseRequested?.Invoke();

    [RelayCommand]
    private void Ingest()
    {
        if (!string.IsNullOrWhiteSpace(SelectedPath))
            IngestRequested?.Invoke(SelectedPath);
    }

    [RelayCommand]
    private void Delete(KnowledgeDocumentViewModel? doc)
    {
        if (doc is not null)
            DeleteRequested?.Invoke(doc.DocId);
    }

    [RelayCommand]
    private void Refresh()
    {
    }

    public override void RefreshStrings()
    {
        base.RefreshStrings();
        PanelTitle = T("knowledge_title");
        Subtitle = T("knowledge_subtitle");
        BrowseLabel = T("btn_browse");
        RefreshLabel = T("btn_refresh");
        IngestLabel = T("knowledge_ingest");
        PathWatermark = T("knowledge_path_wm");
        DeleteLabel = T("btn_delete");
    }
}

public sealed partial class HistorySessionViewModel : ObservableObject
{
    [ObservableProperty] private string _name = "";
    [ObservableProperty] private string _dateTime = "";
    [ObservableProperty] private string _source = "";
    [ObservableProperty] private string _score = "";
    [ObservableProperty] private string _sessionDir = "";
}

public sealed class HistoryFilterOptionViewModel
{
    public required string Key { get; init; }
    public required string Label { get; set; }
}

public sealed partial class HistoryViewModel : ViewModelBase
{
    public override string? PanelHelpTopic => "history";
    private readonly List<SessionHistoryEntry> _allEntries = [];
    private string _sessionsDir = "";
    private int _weeklyGoal = 3;

    [ObservableProperty] private string _filter = "all";
    [ObservableProperty] private string _metricsText = "";
    [ObservableProperty] private string _panelTitle = "";
    [ObservableProperty] private string _filterLabel = "";
    [ObservableProperty] private string _openLabel = "";
    [ObservableProperty] private string _deleteLabel = "";
    [ObservableProperty] private string _refreshLabel = "";
    [ObservableProperty] private HistorySessionViewModel? _selectedSession;
    [ObservableProperty] private HistoryFilterOptionViewModel? _selectedFilterOption;

    public ObservableCollection<HistorySessionViewModel> Sessions { get; } = new();
    public ObservableCollection<HistoryFilterOptionViewModel> FilterOptions { get; } = new();

    public event Action<string>? OpenSessionRequested;
    public event Action<string>? DeleteSessionRequested;

    public void Load(string sessionsDir, int weeklyGoal = 3)
    {
        _sessionsDir = sessionsDir;
        _weeklyGoal = weeklyGoal;
        _allEntries.Clear();
        _allEntries.AddRange(SessionHistoryLoader.LoadAll(sessionsDir));

        var snapshot = EngagementMetrics.ComputeEngagementSnapshot(sessionsDir, weeklyGoal);
        MetricsText = T(
            "history_engagement_metrics",
            snapshot.Streak,
            snapshot.SessionsThisWeek,
            snapshot.WeeklyGoal,
            snapshot.OpenActions,
            snapshot.OverdueActions);

        ApplyFilter();
    }

    partial void OnSelectedFilterOptionChanged(HistoryFilterOptionViewModel? value)
    {
        if (value is not null && Filter != value.Key)
            Filter = value.Key;
    }

    partial void OnFilterChanged(string value)
    {
        SyncSelectedFilterOption();
        ApplyFilter();
    }

    private void SyncSelectedFilterOption()
    {
        var match = FilterOptions.FirstOrDefault(o => o.Key == Filter);
        if (match is not null && !ReferenceEquals(SelectedFilterOption, match))
            SelectedFilterOption = match;
    }

    private void RebuildFilterOptions()
    {
        var current = Filter;
        FilterOptions.Clear();
        foreach (var (key, labelKey) in new (string Key, string LabelKey)[]
        {
            ("all", "history_filter_all"),
            ("this_week", "history_filter_this_week"),
            ("practice", "history_filter_practice"),
            ("overdue", "history_filter_overdue")
        })
        {
            FilterOptions.Add(new HistoryFilterOptionViewModel
            {
                Key = key,
                Label = T(labelKey)
            });
        }

        SelectedFilterOption = FilterOptions.FirstOrDefault(o => o.Key == current) ?? FilterOptions.FirstOrDefault();
    }

    [RelayCommand]
    private void Open(HistorySessionViewModel? session)
    {
        if (session is not null)
            OpenSessionRequested?.Invoke(session.SessionDir);
    }

    [RelayCommand]
    private void Delete(HistorySessionViewModel? session)
    {
        if (session is not null)
            DeleteSessionRequested?.Invoke(session.SessionDir);
    }

    [RelayCommand]
    private void Refresh()
    {
        if (!string.IsNullOrWhiteSpace(_sessionsDir))
            Load(_sessionsDir);
    }

    private void ApplyFilter()
    {
        Sessions.Clear();
        foreach (var entry in SessionHistoryLoader.Filter(_allEntries, Filter))
        {
            Sessions.Add(new HistorySessionViewModel
            {
                Name = entry.Name,
                DateTime = entry.DateTimeDisplay,
                Source = entry.Source,
                Score = entry.Score,
                SessionDir = entry.SessionDir
            });
        }
    }

    public override void RefreshStrings()
    {
        base.RefreshStrings();
        PanelTitle = T("history_title");
        FilterLabel = T("history_filter");
        OpenLabel = T("history_open");
        DeleteLabel = T("btn_delete");
        RefreshLabel = T("btn_refresh");
        RebuildFilterOptions();
        if (!string.IsNullOrWhiteSpace(_sessionsDir))
        {
            var snapshot = EngagementMetrics.ComputeEngagementSnapshot(_sessionsDir, _weeklyGoal);
            MetricsText = T(
                "history_engagement_metrics",
                snapshot.Streak,
                snapshot.SessionsThisWeek,
                snapshot.WeeklyGoal,
                snapshot.OpenActions,
                snapshot.OverdueActions);
        }
    }
}

public sealed class LabeledValueViewModel
{
    public required string Value { get; init; }
    public required string Label { get; init; }
}

public sealed partial class ReviewActionViewModel : ObservableObject
{
    [ObservableProperty] private string _priority = "medium";
    [ObservableProperty] private string _status = "todo";
    [ObservableProperty] private string _title = "";
    [ObservableProperty] private string _description = "";
    [ObservableProperty] private string _reference = "";
    [ObservableProperty] private string _candidateSaid = "";
    [ObservableProperty] private string _whyBetter = "";
    [ObservableProperty] private string _owner = "";
    [ObservableProperty] private string _dueDate = "";

    public string PriorityDisplay =>
        string.IsNullOrEmpty(Priority)
            ? ""
            : char.ToUpperInvariant(Priority[0]) + Priority[1..].ToLowerInvariant();

    public string PriorityColor => Priority.Trim().ToLowerInvariant() switch
    {
        "high" => "#f38ba8",
        "medium" => "#f9e2af",
        "low" => "#a6e3a1",
        _ => "#98989f"
    };

    partial void OnPriorityChanged(string value)
    {
        OnPropertyChanged(nameof(PriorityDisplay));
        OnPropertyChanged(nameof(PriorityColor));
    }

    partial void OnStatusChanged(string value) => OnPropertyChanged(nameof(StatusIndex));

    public int StatusIndex
    {
        get => Status switch
        {
            "in_progress" => 1,
            "done" => 2,
            _ => 0
        };
        set
        {
            var newStatus = value switch
            {
                1 => "in_progress",
                2 => "done",
                _ => "todo"
            };
            if (!string.Equals(Status, newStatus, StringComparison.Ordinal))
                Status = newStatus;
        }
    }

    public Dictionary<string, object?> ToDictionary() => new()
    {
        ["priority"] = Priority,
        ["status"] = Status,
        ["title"] = Title,
        ["description"] = Description,
        ["reference_from_meeting"] = Reference,
        ["candidate_response"] = CandidateSaid,
        ["why_better"] = WhyBetter,
        ["owner"] = Owner,
        ["due_date"] = DueDate
    };

    public static ReviewActionViewModel FromDictionary(IReadOnlyDictionary<string, object?> action) => new()
    {
        Priority = action.GetValueOrDefault("priority")?.ToString() ?? "medium",
        Status = NormalizeStatus(action.GetValueOrDefault("status")?.ToString()),
        Title = action.GetValueOrDefault("title")?.ToString() ?? "",
        Description = action.GetValueOrDefault("description")?.ToString() ?? "",
        Reference = action.GetValueOrDefault("reference_from_meeting")?.ToString()
            ?? action.GetValueOrDefault("reference")?.ToString() ?? "",
        CandidateSaid = action.GetValueOrDefault("candidate_response")?.ToString()
            ?? action.GetValueOrDefault("what_candidate_said")?.ToString() ?? "",
        WhyBetter = action.GetValueOrDefault("why_better")?.ToString()
            ?? action.GetValueOrDefault("improvement_reason")?.ToString() ?? "",
        Owner = action.GetValueOrDefault("owner")?.ToString() ?? "",
        DueDate = action.GetValueOrDefault("due_date")?.ToString() ?? ""
    };

    private static string NormalizeStatus(string? status) =>
        status?.Trim().ToLowerInvariant() switch
        {
            "in_progress" or "in progress" or "doing" => "in_progress",
            "done" or "complete" or "completed" => "done",
            _ => "todo"
        };
}

public sealed partial class ReviewQuestionViewModel : ObservableObject
{
    [ObservableProperty] private string _question = "";
    [ObservableProperty] private string _answer = "";
    [ObservableProperty] private string _betterAnswer = "";
}

public sealed partial class ReviewViewModel : ViewModelBase
{
    public override string? PanelHelpTopic => "review";
    [ObservableProperty] private string _summaryText = "";
    [ObservableProperty] private string _feedbackText = "";
    [ObservableProperty] private string _score = "";
    [ObservableProperty] private bool _isProcessing;
    [ObservableProperty] private string _processingBanner = "";
    [ObservableProperty] private bool _canExport;
    [ObservableProperty] private bool _canReprocess;
    [ObservableProperty] private bool _canOpenFolder;
    [ObservableProperty] private bool _invertSpeakers;
    [ObservableProperty] private int _selectedTab;
    [ObservableProperty] private string _panelTitle = "";
    [ObservableProperty] private string _tabSummary = "";
    [ObservableProperty] private string _tabActions = "";
    [ObservableProperty] private string _tabQuestions = "";
    [ObservableProperty] private string _tabFeedback = "";
    [ObservableProperty] private string _actionsColPriority = "";
    [ObservableProperty] private string _actionsColStatus = "";
    [ObservableProperty] private string _actionsColTitle = "";
    [ObservableProperty] private string _actionsColDescription = "";
    [ObservableProperty] private string _actionsColReference = "";
    [ObservableProperty] private string _actionsColCandidateSaid = "";
    [ObservableProperty] private string _actionsColWhyBetter = "";
    [ObservableProperty] private string _actionsColOwner = "";
    [ObservableProperty] private string _actionsColDueDate = "";
    [ObservableProperty] private string _questionsColQuestion = "";
    [ObservableProperty] private string _questionsColYourAnswer = "";
    [ObservableProperty] private string _questionsColBetterAnswer = "";
    [ObservableProperty] private string _exportNotionLabel = "";
    [ObservableProperty] private string _openIcalLabel = "";
    [ObservableProperty] private string _openFolderLabel = "";
    [ObservableProperty] private string _reprocessLabel = "";
    [ObservableProperty] private string _invertSpeakersLabel = "";
    [ObservableProperty] private string _reflectionGroupHeader = "";
    [ObservableProperty] private string _wentBetterLabel = "";
    [ObservableProperty] private string _wentBetterHint = "";
    [ObservableProperty] private string _changeNextLabel = "";
    [ObservableProperty] private string _changeNextHint = "";
    [ObservableProperty] private string _saveReflectionLabel = "";
    [ObservableProperty] private string _reflectionStatus = "";
    [ObservableProperty] private string _wentBetterText = "";
    [ObservableProperty] private string _changeNextText = "";
    [ObservableProperty] private bool _canSaveReflection;

    public ObservableCollection<ReviewActionViewModel> ActionItems { get; } = new();
    public ObservableCollection<ReviewQuestionViewModel> Questions { get; } = new();
    public ObservableCollection<LabeledValueViewModel> ActionStatusOptions { get; } = new();

    public event Action? ExportNotionRequested;
    public event Action? ReprocessRequested;
    public event Action? ExportIcalRequested;
    public event Action? OpenFolderRequested;
    public event Action? SaveReflectionRequested;
    public event Action<int, string>? ActionStatusChanged;

    public double ScoreValue =>
        double.TryParse(Score, System.Globalization.NumberStyles.Any,
            System.Globalization.CultureInfo.InvariantCulture, out var value)
            ? value
            : 0;

    partial void OnScoreChanged(string value) => OnPropertyChanged(nameof(ScoreValue));

    [RelayCommand]
    private void ExportNotion() => ExportNotionRequested?.Invoke();

    [RelayCommand]
    private void Reprocess() => ReprocessRequested?.Invoke();

    [RelayCommand]
    private void ExportIcal() => ExportIcalRequested?.Invoke();

    [RelayCommand]
    private void OpenFolder() => OpenFolderRequested?.Invoke();

    [RelayCommand]
    private void SaveReflection() => SaveReflectionRequested?.Invoke();

    public void LoadReflection(string wentBetter, string changeNext, bool enabled)
    {
        WentBetterText = wentBetter;
        ChangeNextText = changeNext;
        CanSaveReflection = enabled;
        ReflectionStatus = "";
    }

    public void SetActionItems(IEnumerable<ReviewActionViewModel> items)
    {
        ActionItems.Clear();
        foreach (var item in items)
        {
            item.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(ReviewActionViewModel.Status))
                {
                    var index = ActionItems.IndexOf(item);
                    if (index >= 0)
                        ActionStatusChanged?.Invoke(index, item.Status);
                }
            };
            ActionItems.Add(item);
        }
    }

    public void SetQuestions(IEnumerable<ReviewQuestionRow> rows)
    {
        Questions.Clear();
        foreach (var row in rows)
        {
            Questions.Add(new ReviewQuestionViewModel
            {
                Question = row.Question,
                Answer = row.Answer,
                BetterAnswer = row.BetterAnswer
            });
        }
    }

    public override void RefreshStrings()
    {
        base.RefreshStrings();
        PanelTitle = T("review_title");
        TabSummary = T("review_tab_summary");
        TabActions = T("review_tab_actions");
        TabQuestions = T("review_tab_questions");
        TabFeedback = T("review_tab_feedback");
        ActionsColPriority = T("review_actions_col_priority");
        ActionsColStatus = T("review_actions_col_status");
        ActionsColTitle = T("review_actions_col_title");
        ActionsColDescription = T("review_actions_col_description");
        ActionsColReference = T("review_actions_col_reference");
        ActionsColCandidateSaid = T("review_actions_col_candidate_said");
        ActionsColWhyBetter = T("review_actions_col_why_better");
        ActionsColOwner = T("review_actions_col_owner");
        ActionsColDueDate = T("review_actions_col_due_date");
        QuestionsColQuestion = T("review_questions_col_question");
        QuestionsColYourAnswer = T("review_questions_col_your_answer");
        QuestionsColBetterAnswer = T("review_questions_col_better_answer");
        ActionStatusOptions.Clear();
        ActionStatusOptions.Add(new LabeledValueViewModel { Value = "todo", Label = T("action_status_todo") });
        ActionStatusOptions.Add(new LabeledValueViewModel { Value = "in_progress", Label = T("action_status_in_progress") });
        ActionStatusOptions.Add(new LabeledValueViewModel { Value = "done", Label = T("action_status_done") });
        ExportNotionLabel = T("review_export_notion");
        OpenIcalLabel = T("review_open_ical");
        OpenFolderLabel = T("review_open_folder");
        ReprocessLabel = T("review_reprocess");
        InvertSpeakersLabel = T("review_invert_speakers");
        ReflectionGroupHeader = T("review_reflection_grp");
        WentBetterLabel = T("review_reflection_went_better");
        WentBetterHint = T("review_reflection_went_better_hint");
        ChangeNextLabel = T("review_reflection_change_next");
        ChangeNextHint = T("review_reflection_change_next_hint");
        SaveReflectionLabel = T("review_reflection_save");
        ProcessingBanner = T("review_processing_banner");
    }
}

public sealed partial class PracticeViewModel : ViewModelBase
{
    public override string? PanelHelpTopic => "practice";
    [ObservableProperty] private string _company = "";
    [ObservableProperty] private string _role = "";
    [ObservableProperty] private string _objective = "";
    [ObservableProperty] private string _jobDescription = "";
    [ObservableProperty] private string _background = "";
    [ObservableProperty] private string _cvFilePath = "";
    [ObservableProperty] private string _language = "en";
    [ObservableProperty] private int _plannedDuration = 30;
    [ObservableProperty] private string _status = "";
    [ObservableProperty] private string _panelTitle = "";
    [ObservableProperty] private string _subtitle = "";
    [ObservableProperty] private string _jobDetailsHeader = "";
    [ObservableProperty] private string _backgroundHeader = "";
    [ObservableProperty] private string _optionsHeader = "";
    [ObservableProperty] private string _companyWatermark = "";
    [ObservableProperty] private string _roleWatermark = "";
    [ObservableProperty] private string _objectiveWatermark = "";
    [ObservableProperty] private string _jobDescWatermark = "";
    [ObservableProperty] private string _cvFileLabel = "";
    [ObservableProperty] private string _browseCvLabel = "";
    [ObservableProperty] private string _backgroundLabel = "";
    [ObservableProperty] private string _backgroundWatermark = "";
    [ObservableProperty] private string _languageLabel = "";
    [ObservableProperty] private string _durationLabel = "";
    [ObservableProperty] private string _startLabel = "";

    public event Action<Dictionary<string, string>>? StartPracticeRequested;
    public event Action? BrowseCvRequested;

    [RelayCommand]
    private void BrowseCv() => BrowseCvRequested?.Invoke();

    [RelayCommand]
    private void StartPractice()
    {
        if (string.IsNullOrWhiteSpace(Company) || string.IsNullOrWhiteSpace(Role))
        {
            Status = T("practice_err_required");
            return;
        }

        Status = string.Empty;
        StartPracticeRequested?.Invoke(new Dictionary<string, string>
        {
            ["company"] = Company.Trim(),
            ["role"] = Role.Trim(),
            ["objective"] = Objective.Trim(),
            ["job_description"] = JobDescription.Trim(),
            ["background"] = Background.Trim(),
            ["language"] = Language,
            ["planned_time"] = Math.Clamp(PlannedDuration, 10, 120).ToString()
        });
    }

    public void SetCvFile(string path, string? parsedText)
    {
        CvFilePath = Path.GetFileName(path);
        if (!string.IsNullOrWhiteSpace(parsedText))
            Background = parsedText;
    }

    public override void RefreshStrings()
    {
        base.RefreshStrings();
        PanelTitle = T("practice_title");
        Subtitle = T("practice_subtitle");
        JobDetailsHeader = T("practice_grp_job");
        BackgroundHeader = T("practice_grp_background");
        OptionsHeader = T("practice_grp_options");
        CompanyWatermark = T("practice_company_wm");
        RoleWatermark = T("practice_role_wm");
        ObjectiveWatermark = T("practice_objective_hint");
        JobDescWatermark = T("practice_job_desc_hint");
        CvFileLabel = T("practice_cv_file");
        BrowseCvLabel = T("practice_select_cv");
        BackgroundLabel = T("practice_background");
        BackgroundWatermark = T("practice_background_hint");
        LanguageLabel = T("practice_language_label");
        DurationLabel = T("practice_duration");
        StartLabel = T("practice_btn_start");
    }
}

public sealed partial class CareerViewModel : ViewModelBase
{
    public override string? PanelHelpTopic => "career";
    [ObservableProperty] private string _cvFilePath = "";
    [ObservableProperty] private string _cvText = "";
    [ObservableProperty] private string _jobDescription = "";
    [ObservableProperty] private string _cvTargetRole = "";
    [ObservableProperty] private string _companyName = "";
    [ObservableProperty] private string _tone = "";
    [ObservableProperty] private string _linkedInTargetRole = "";
    [ObservableProperty] private string _resultText = "";
    [ObservableProperty] private bool _isRunning;
    [ObservableProperty] private string? _runningAction;

    public string ReshapeButtonLabel => ButtonLabel("cv", ReshapeLabel);
    public string CoverButtonLabel => ButtonLabel("cover", CoverLabel);
    public string MatchButtonLabel => ButtonLabel("match", MatchLabel);
    public string KeywordsButtonLabel => ButtonLabel("keywords", KeywordsLabel);
    public string LinkedInButtonLabel => ButtonLabel("linkedin", LinkedInLabel);

    partial void OnIsRunningChanged(bool value)
    {
        if (!value)
            RunningAction = null;
        NotifyButtonLabels();
    }

    partial void OnRunningActionChanged(string? value) => NotifyButtonLabels();

    private void NotifyButtonLabels()
    {
        OnPropertyChanged(nameof(ReshapeButtonLabel));
        OnPropertyChanged(nameof(CoverButtonLabel));
        OnPropertyChanged(nameof(MatchButtonLabel));
        OnPropertyChanged(nameof(KeywordsButtonLabel));
        OnPropertyChanged(nameof(LinkedInButtonLabel));
    }

    private string ButtonLabel(string action, string defaultLabel) =>
        IsRunning && string.Equals(RunningAction, action, StringComparison.Ordinal)
            ? T("career_generating")
            : defaultLabel;

    private void BeginRun(string action)
    {
        RunningAction = action;
        StatusMessage = T("career_generating");
    }
    [ObservableProperty] private string _panelTitle = "";
    [ObservableProperty] private string _subtitle = "";
    [ObservableProperty] private string _statusMessage = "";
    [ObservableProperty] private string _resultPlaceholder = "";
    [ObservableProperty] private string _exportMdLabel = "";
    [ObservableProperty] private string _exportPdfLabel = "";
    [ObservableProperty] private string _exportDocxLabel = "";
    [ObservableProperty] private bool _canExport;

    [ObservableProperty] private string _sharedInputsHeader = "";
    [ObservableProperty] private string _cvFileLabel = "";
    [ObservableProperty] private string _cvFileHint = "";
    [ObservableProperty] private string _browseCvLabel = "";
    [ObservableProperty] private string _cvTextLabel = "";
    [ObservableProperty] private string _cvTextHint = "";
    [ObservableProperty] private string _jobDescriptionLabel = "";
    [ObservableProperty] private string _jdHint = "";
    [ObservableProperty] private string _tabCv = "";
    [ObservableProperty] private string _tabCoverLetter = "";
    [ObservableProperty] private string _tabMatch = "";
    [ObservableProperty] private string _tabKeywords = "";
    [ObservableProperty] private string _tabLinkedIn = "";
    [ObservableProperty] private string _targetRoleLabel = "";
    [ObservableProperty] private string _roleHint = "";
    [ObservableProperty] private string _companyLabel = "";
    [ObservableProperty] private string _companyHint = "";
    [ObservableProperty] private string _toneLabel = "";
    [ObservableProperty] private string _toneHint = "";
    [ObservableProperty] private string _matchHint = "";
    [ObservableProperty] private string _keywordsHint = "";
    [ObservableProperty] private string _linkedInHint = "";
    [ObservableProperty] private string _reshapeLabel = "";
    [ObservableProperty] private string _coverLabel = "";
    [ObservableProperty] private string _matchLabel = "";
    [ObservableProperty] private string _keywordsLabel = "";
    [ObservableProperty] private string _linkedInLabel = "";

    private Dictionary<string, object?> _lastResultPayload = new();
    private string _lastResultTitle = "";

    public event Action<Dictionary<string, string>>? CvReshapeRequested;
    public event Action<Dictionary<string, string>>? CoverLetterRequested;
    public event Action<Dictionary<string, string>>? JdMatchRequested;
    public event Action<Dictionary<string, string>>? KeywordOptimizeRequested;
    public event Action<Dictionary<string, string>>? LinkedInOptimizeRequested;
    public event Action? BrowseCvRequested;
    public event Action<string>? ExportRequested;

    public void SetCvFile(string path, string? parsedText)
    {
        CvFilePath = path;
        if (!string.IsNullOrWhiteSpace(parsedText))
            CvText = parsedText.Trim();
    }

    [RelayCommand]
    private void BrowseCv() => BrowseCvRequested?.Invoke();

    [RelayCommand]
    private void RunCv()
    {
        if (IsRunning)
            return;

        if (!ValidateCvJd(out var errorKey))
        {
            StatusMessage = T(errorKey);
            return;
        }

        BeginRun("cv");
        CvReshapeRequested?.Invoke(new Dictionary<string, string>
        {
            ["cv_text"] = CvText.Trim(),
            ["job_description"] = JobDescription.Trim(),
            ["target_role"] = CvTargetRole.Trim()
        });
    }

    [RelayCommand]
    private void RunCoverLetter()
    {
        if (IsRunning)
            return;

        if (!ValidateCvJd(out var errorKey))
        {
            StatusMessage = T(errorKey);
            return;
        }

        BeginRun("cover");
        CoverLetterRequested?.Invoke(new Dictionary<string, string>
        {
            ["cv_text"] = CvText.Trim(),
            ["job_description"] = JobDescription.Trim(),
            ["company_name"] = CompanyName.Trim(),
            ["tone"] = string.IsNullOrWhiteSpace(Tone) ? "professional" : Tone.Trim()
        });
    }

    [RelayCommand]
    private void RunJdMatch()
    {
        if (IsRunning)
            return;

        if (!ValidateCvJd(out var errorKey))
        {
            StatusMessage = T(errorKey);
            return;
        }

        BeginRun("match");
        JdMatchRequested?.Invoke(new Dictionary<string, string>
        {
            ["cv_text"] = CvText.Trim(),
            ["job_description"] = JobDescription.Trim()
        });
    }

    [RelayCommand]
    private void RunKeywords()
    {
        if (IsRunning)
            return;

        if (!ValidateCvJd(out var errorKey))
        {
            StatusMessage = T(errorKey);
            return;
        }

        BeginRun("keywords");
        KeywordOptimizeRequested?.Invoke(new Dictionary<string, string>
        {
            ["cv_text"] = CvText.Trim(),
            ["job_description"] = JobDescription.Trim()
        });
    }

    [RelayCommand]
    private void RunLinkedIn()
    {
        if (IsRunning)
            return;

        if (string.IsNullOrWhiteSpace(CvText) || string.IsNullOrWhiteSpace(JobDescription) || string.IsNullOrWhiteSpace(LinkedInTargetRole))
        {
            StatusMessage = T("career_err_required_linkedin_shared");
            return;
        }

        BeginRun("linkedin");
        LinkedInOptimizeRequested?.Invoke(new Dictionary<string, string>
        {
            ["current_profile"] = CvText.Trim(),
            ["target_role"] = LinkedInTargetRole.Trim(),
            ["job_description"] = JobDescription.Trim()
        });
    }

    [RelayCommand]
    private void ExportMarkdown() => ExportRequested?.Invoke("md");

    [RelayCommand]
    private void ExportPdf() => ExportRequested?.Invoke("pdf");

    [RelayCommand]
    private void ExportDocx() => ExportRequested?.Invoke("docx");

    public void SetLastResult(string title, Dictionary<string, object?> payload)
    {
        _lastResultTitle = title;
        _lastResultPayload = payload;
        CanExport = payload.Count > 0 && !payload.ContainsKey("__error__");
    }

    public (string Title, Dictionary<string, object?> Payload) GetLastResult() =>
        (_lastResultTitle, _lastResultPayload);

    private bool ValidateCvJd(out string errorKey)
    {
        if (string.IsNullOrWhiteSpace(CvText) || string.IsNullOrWhiteSpace(JobDescription))
        {
            errorKey = "career_err_required_cv_jd";
            return false;
        }

        errorKey = "";
        return true;
    }

    public override void RefreshStrings()
    {
        base.RefreshStrings();
        PanelTitle = T("career_title");
        Subtitle = T("career_subtitle");
        ResultPlaceholder = T("career_result_placeholder");
        SharedInputsHeader = T("career_shared_inputs");
        CvFileLabel = T("career_cv_file");
        CvFileHint = T("career_cv_file_hint");
        BrowseCvLabel = T("btn_browse");
        CvTextLabel = T("career_cv_text");
        CvTextHint = T("career_cv_text_hint");
        JobDescriptionLabel = T("career_job_description");
        JdHint = T("career_jd_hint");
        TabCv = T("career_tab_cv");
        TabCoverLetter = T("career_tab_cover_letter");
        TabMatch = T("career_tab_match");
        TabKeywords = T("career_tab_keywords");
        TabLinkedIn = T("career_tab_linkedin");
        TargetRoleLabel = T("career_target_role");
        RoleHint = T("career_role_hint");
        CompanyLabel = T("career_company");
        CompanyHint = T("career_company_hint");
        ToneLabel = T("career_tone");
        ToneHint = T("career_tone_hint");
        MatchHint = T("career_tab_match_hint");
        KeywordsHint = T("career_tab_keywords_hint");
        LinkedInHint = T("career_tab_linkedin_hint");
        ReshapeLabel = T("career_btn_reshape");
        CoverLabel = T("career_btn_cover_letter");
        MatchLabel = T("career_btn_match");
        KeywordsLabel = T("career_btn_keywords");
        LinkedInLabel = T("career_btn_linkedin");
        ExportMdLabel = T("career_export_md");
        ExportPdfLabel = T("career_export_pdf");
        ExportDocxLabel = T("career_export_docx");
        NotifyButtonLabels();
    }
}

public sealed partial class SettingsViewModel : ViewModelBase
{
    public override string? PanelHelpTopic => "settings_manual";
    [ObservableProperty] private string _uiLanguage = "en";
    [ObservableProperty] private string _licenseKey = "";
    [ObservableProperty] private string _licenseEmail = "";
    [ObservableProperty] private bool _speakerSwap;
    [ObservableProperty] private bool _callMonitoring = true;
    [ObservableProperty] private string _statusMessage = "";

    [ObservableProperty] private string _llmProvider = "ollama";
    [ObservableProperty] private string _llmModel = "";
    [ObservableProperty] private string _ollamaBaseUrl = "";
    [ObservableProperty] private string _transcriptionProvider = "local";
    [ObservableProperty] private string _whisperModel = "large-v3-turbo-q4";
    [ObservableProperty] private string _transcriptionModel = "";
    [ObservableProperty] private string _languageHint = "auto";
    [ObservableProperty] private string _audioCaptureMode = "native";
    [ObservableProperty] private string _blackholeDeviceName = "";
    [ObservableProperty] private string _ragEmbedProvider = "ollama";
    [ObservableProperty] private double _transcriptionSegmentDuration = 3.0;
    [ObservableProperty] private double _transcriptionOverlapDuration = 0.5;
    [ObservableProperty] private int _suggestionInterval = 20;
    [ObservableProperty] private int _engagementWeeklyGoal = 3;

    [ObservableProperty] private string _openAiApiKey = "";
    [ObservableProperty] private string _anthropicApiKey = "";
    [ObservableProperty] private string _geminiApiKey = "";
    [ObservableProperty] private string _groqApiKey = "";
    [ObservableProperty] private string _openrouterApiKey = "";
    [ObservableProperty] private string _deepgramApiKey = "";
    [ObservableProperty] private string _notionToken = "";
    [ObservableProperty] private string _notionPageId = "";
    [ObservableProperty] private string _notionDatabaseId = "";
    [ObservableProperty] private string _trialToken = "";
    [ObservableProperty] private string _onlineEvalModel = "";
    [ObservableProperty] private string _postcallEvalModel = "";
    [ObservableProperty] private string _aggregateDeviceName = "";
    [ObservableProperty] private string _ollamaEmbedModel = "nomic-embed-text";
    [ObservableProperty] private int _mlxLmMaxTokens = 4096;
    [ObservableProperty] private string _mlxEmbedModel = "";
    [ObservableProperty] private int _mlxEmbedMaxLength = 512;
    [ObservableProperty] private string _openAiBaseUrl = "https://api.openai.com/v1";
    [ObservableProperty] private string _licenseStatus = "";
    [ObservableProperty] private string _panelTitle = "";
    [ObservableProperty] private string _saveLabel = "";
    [ObservableProperty] private string _languageLabel = "";

    public IReadOnlyList<string> LanguageOptions { get; } = ["en", "pt", "es", "fr"];
    public IReadOnlyList<string> LlmProviders { get; } =
        ["ollama", "mlx_lm", "openai", "anthropic", "gemini", "groq", "openrouter"];
    public IReadOnlyList<string> TranscriptionProviders { get; } =
        ["local", "openai", "groq", "deepgram"];
    public IReadOnlyList<string> LanguageHints { get; } = ["auto", "en", "pt", "es", "fr"];
    public IReadOnlyList<string> AudioCaptureModes { get; } =
        ["native", "virtual", "mic_only", "auto"];
    public IReadOnlyList<string> RagEmbedProviders { get; } = ["ollama", "mlx"];

    public bool IsMlxLlmProvider => string.Equals(LlmProvider, "mlx_lm", StringComparison.OrdinalIgnoreCase);
    public bool IsOllamaLlmProvider => string.Equals(LlmProvider, "ollama", StringComparison.OrdinalIgnoreCase);
    public bool IsMlxEmbedProvider => string.Equals(RagEmbedProvider, "mlx", StringComparison.OrdinalIgnoreCase);
    public bool IsOllamaEmbedProvider => !IsMlxEmbedProvider;

    /// <summary>BlackHole / aggregate names are only used for macOS virtual capture.</summary>
    public bool ShowVirtualDeviceSettings =>
        OperatingSystem.IsMacOS() &&
        string.Equals(NormalizedAudioCaptureMode, "virtual", StringComparison.OrdinalIgnoreCase);

    private string NormalizedAudioCaptureMode =>
        AudioCaptureMode.Trim().ToLowerInvariant().Replace("-", "_");

    partial void OnLlmProviderChanged(string value)
    {
        OnPropertyChanged(nameof(IsMlxLlmProvider));
        OnPropertyChanged(nameof(IsOllamaLlmProvider));
    }

    partial void OnRagEmbedProviderChanged(string value)
    {
        OnPropertyChanged(nameof(IsMlxEmbedProvider));
        OnPropertyChanged(nameof(IsOllamaEmbedProvider));
    }

    partial void OnAudioCaptureModeChanged(string value) =>
        OnPropertyChanged(nameof(ShowVirtualDeviceSettings));

    public event Action? SaveRequested;
    public event Action? ClearSessionsRequested;
    public event Action? ClearKnowledgeRequested;
    public event Action? ActivateLicenseRequested;
    public event Action? ActivateTrialRequested;
    public event Action? TestLlmRequested;
    public event Action? TestSttRequested;

    public static SettingsViewModel FromSettings(Coach.Core.Config.Settings s) => new()
    {
        UiLanguage = s.UiLanguage,
        SpeakerSwap = s.SpeakerSwap,
        CallMonitoring = s.CallMonitoringEnabled,
        LlmProvider = s.LlmProvider,
        LlmModel = s.LlmModel,
        OllamaBaseUrl = s.OllamaBaseUrl,
        TranscriptionProvider = s.TranscriptionProvider,
        WhisperModel = s.WhisperModel,
        TranscriptionModel = s.TranscriptionModel,
        LanguageHint = s.LanguageHint,
        AudioCaptureMode = s.AudioCaptureMode,
        BlackholeDeviceName = s.BlackholeDeviceName,
        RagEmbedProvider = s.RagEmbedProvider,
        TranscriptionSegmentDuration = s.TranscriptionSegmentDuration,
        TranscriptionOverlapDuration = s.TranscriptionOverlapDuration,
        SuggestionInterval = s.SuggestionInterval,
        EngagementWeeklyGoal = s.EngagementWeeklyGoal,
        OpenAiApiKey = s.OpenAiApiKey,
        AnthropicApiKey = s.AnthropicApiKey,
        GeminiApiKey = s.GeminiApiKey,
        GroqApiKey = s.GroqApiKey,
        OpenrouterApiKey = s.OpenRouterApiKey,
        DeepgramApiKey = s.DeepgramApiKey,
        NotionToken = s.NotionToken,
        NotionPageId = s.NotionDefaultPageId,
        NotionDatabaseId = s.NotionDefaultDatabaseId,
        OnlineEvalModel = s.OnlineEvalModel,
        PostcallEvalModel = s.PostcallEvalModel,
        AggregateDeviceName = s.AggregateDeviceName,
        OllamaEmbedModel = s.OllamaEmbedModel,
        MlxLmMaxTokens = s.MlxLmMaxTokens,
        MlxEmbedModel = s.MlxEmbedModel,
        MlxEmbedMaxLength = s.MlxEmbedMaxLength,
        OpenAiBaseUrl = s.OpenAiBaseUrl
    };

    [RelayCommand]
    private void Save() => SaveRequested?.Invoke();

    [RelayCommand]
    private void ActivateLicense() => ActivateLicenseRequested?.Invoke();

    [RelayCommand]
    private void ActivateTrial() => ActivateTrialRequested?.Invoke();

    [RelayCommand]
    private void TestLlm() => TestLlmRequested?.Invoke();

    [RelayCommand]
    private void TestStt() => TestSttRequested?.Invoke();

    [RelayCommand]
    private void ClearSessions() => ClearSessionsRequested?.Invoke();

    [RelayCommand]
    private void ClearKnowledge() => ClearKnowledgeRequested?.Invoke();

    public void PrefillActivation(Dictionary<string, string> payload)
    {
        if (payload.TryGetValue("email", out var email))
            LicenseEmail = email;
        if (payload.TryGetValue("token", out var token))
            TrialToken = token;
        if (payload.TryGetValue("license_key", out var key))
            LicenseKey = key;
    }

    public override void RefreshStrings()
    {
        base.RefreshStrings();
        PanelTitle = T("settings_title");
        PopulateSettingsLabels();
    }
}

public sealed partial class HelpViewModel : ViewModelBase
{
    [ObservableProperty] private string _helpText = "";
    [ObservableProperty] private HelpSectionViewModel? _selectedSection;
    [ObservableProperty] private string _sectionTitle = "";
    [ObservableProperty] private string _sectionBody = "";
    [ObservableProperty] private string _topicsTitle = "";

    public ObservableCollection<HelpSectionViewModel> Sections { get; } = new();

    public override void RefreshStrings()
    {
        HelpText = T("help_body");
        TopicsTitle = T("help_topics");
        LoadSections();
    }

    partial void OnSelectedSectionChanged(HelpSectionViewModel? value) => UpdateSelectedSection();

    private void LoadSections()
    {
        var prior = SelectedSection?.Key;
        Sections.Clear();
        foreach (var section in HelpContent.GetSections(Strings.CurrentLanguage))
            Sections.Add(new HelpSectionViewModel(section.Key, section.Title, section.Body));

        SelectedSection = Sections.FirstOrDefault(s => s.Key == prior) ?? Sections.FirstOrDefault();
        UpdateSelectedSection();
    }

    private void UpdateSelectedSection()
    {
        SectionTitle = SelectedSection?.Title ?? T("help_title");
        SectionBody = SelectedSection?.Body ?? HelpText;
    }
}

public sealed class HelpSectionViewModel
{
    public HelpSectionViewModel(string key, string title, string body)
    {
        Key = key;
        Title = title;
        Body = body;
    }

    public string Key { get; }
    public string Title { get; }
    public string Body { get; }
}

public sealed partial class OverlayViewModel : ViewModelBase
{
    private const int MaxCards = 24;
    private static readonly TimeSpan AutoHideDelay = TimeSpan.FromMinutes(2);
    private CancellationTokenSource? _hideCts;

    [ObservableProperty] private bool _isVisible;
    [ObservableProperty] private bool _isLive;
    [ObservableProperty] private bool _isMinimized;
    [ObservableProperty] private bool _showEmptyHint = true;
    [ObservableProperty] private string _title = "";
    [ObservableProperty] private string _emptyHint = "";
    [ObservableProperty] private string _liveLabel = "";
    [ObservableProperty] private string _minimizeLabel = "";

    public ObservableCollection<OverlaySuggestionItem> SuggestionCards { get; } = new();

    public override void RefreshStrings()
    {
        Title = T("overlay_title");
        EmptyHint = T("overlay_empty");
        LiveLabel = T("overlay_live");
        UpdateMinimizeLabel();
    }

    partial void OnIsMinimizedChanged(bool value) => UpdateMinimizeLabel();

    private void UpdateMinimizeLabel() =>
        MinimizeLabel = IsMinimized ? T("overlay_expand") : T("overlay_minimize");

    public void Show()
    {
        CancelDelayedHide();
        IsVisible = true;
    }

    public void Hide()
    {
        CancelDelayedHide();
        IsVisible = false;
    }

    public void Clear()
    {
        SuggestionCards.Clear();
        ShowEmptyHint = true;
    }

    public void AddSuggestions(IEnumerable<OverlaySuggestionItem> items)
    {
        var batch = items.ToList();
        if (batch.Count == 0)
            return;

        foreach (var item in batch)
            SuggestionCards.Insert(0, item);

        while (SuggestionCards.Count > MaxCards)
            SuggestionCards.RemoveAt(SuggestionCards.Count - 1);

        ShowEmptyHint = SuggestionCards.Count == 0;
        IsVisible = true;
        ResetAutoHideTimer();
    }

    public void ScheduleDelayedHide(TimeSpan delay)
    {
        CancelDelayedHide();
        _hideCts = new CancellationTokenSource();
        var token = _hideCts.Token;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(delay, token).ConfigureAwait(false);
                UiThread.Post(Hide);
            }
            catch (OperationCanceledException)
            {
            }
        }, token);
    }

    public void ResetAutoHideTimer() => ScheduleDelayedHide(AutoHideDelay);

    public void CancelDelayedHide()
    {
        _hideCts?.Cancel();
        _hideCts = null;
    }

    [RelayCommand]
    private void ToggleMinimize() => IsMinimized = !IsMinimized;
}

public sealed partial class OnboardingViewModel : ViewModelBase
{
    [ObservableProperty] private int _currentPage;
    [ObservableProperty] private string _windowTitle = "";
    [ObservableProperty] private string _welcomeHeader = "";
    [ObservableProperty] private string _welcomeBody = "";
    [ObservableProperty] private string _licenseHeader = "";
    [ObservableProperty] private string _licenseEmailWatermark = "";
    [ObservableProperty] private string _licenseKeyWatermark = "";
    [ObservableProperty] private string _trialTokenWatermark = "";
    [ObservableProperty] private string _activateLicenseLabel = "";
    [ObservableProperty] private string _activateTrialLabel = "";
    [ObservableProperty] private string _checkHeader = "";
    [ObservableProperty] private string _checkNote = "";
    [ObservableProperty] private string _languageHeader = "";
    [ObservableProperty] private string _languageBody = "";
    [ObservableProperty] private string _readyHeader = "";
    [ObservableProperty] private string _readyBody = "";
    [ObservableProperty] private string _skipLabel = "";
    [ObservableProperty] private string _backLabel = "";
    [ObservableProperty] private string _nextLabel = "";
    [ObservableProperty] private string _licenseKey = "";
    [ObservableProperty] private string _licenseEmail = "";
    [ObservableProperty] private string _trialToken = "";
    [ObservableProperty] private string _selectedLanguage = "en";
    [ObservableProperty] private string _licenseStatus = "";
    [ObservableProperty] private string _prereqOllama = "";
    [ObservableProperty] private string _prereqAudio = "";
    [ObservableProperty] private string _prereqWhisper = "";
    [ObservableProperty] private bool _prereqsReady;

    public int PageCount => 5;

    public event Action? ActivateLicenseRequested;
    public event Action? ActivateTrialRequested;
    public event Action? RunPrereqChecksRequested;

    public override void RefreshStrings()
    {
        WindowTitle = T("onboard_title");
        WelcomeHeader = T("onboard_welcome_hdr");
        WelcomeBody = T("onboard_welcome_body");
        LicenseHeader = T("onboard_license_hdr");
        LicenseEmailWatermark = T("onboard_license_email");
        LicenseKeyWatermark = T("onboard_license_key");
        TrialTokenWatermark = T("onboard_trial_token");
        ActivateLicenseLabel = T("onboard_btn_activate_license");
        ActivateTrialLabel = T("onboard_btn_activate_trial");
        CheckHeader = T("onboard_check_hdr");
        CheckNote = T("onboard_check_note");
        LanguageHeader = T("onboard_lang_hdr");
        LanguageBody = T("onboard_lang_body");
        ReadyHeader = T("onboard_ready_hdr");
        ReadyBody = T("onboard_ready_body");
        SkipLabel = T("onboard_btn_skip");
        BackLabel = T("onboard_btn_back");
        NextLabel = T("onboard_btn_next");
        ResetPrereqPlaceholders();
    }

    public void ResetPrereqPlaceholders()
    {
        if (IsPrereqPending(PrereqOllama))
            PrereqOllama = T("onboard_prereq_llm_checking");
        if (IsPrereqPending(PrereqWhisper))
            PrereqWhisper = T("onboard_prereq_stt_checking");
        PrereqAudio = OperatingSystem.IsWindows()
            ? T("onboard_prereq_audio_hint_win")
            : T("onboard_prereq_audio_hint_mac");
    }

    private static bool IsPrereqPending(string text) =>
        string.IsNullOrWhiteSpace(text) || text.Contains('…');

    [RelayCommand]
    private void Next()
    {
        if (CurrentPage == 1)
            RunPrereqChecksRequested?.Invoke();
        if (CurrentPage < PageCount - 1)
            CurrentPage++;
    }

    [RelayCommand]
    private void Back()
    {
        if (CurrentPage > 0)
            CurrentPage--;
    }

    [RelayCommand]
    private void Skip()
    {
        CurrentPage = PageCount - 1;
    }

    [RelayCommand]
    private void ActivateLicense() => ActivateLicenseRequested?.Invoke();

    [RelayCommand]
    private void ActivateTrial() => ActivateTrialRequested?.Invoke();

    public void ApplyActivation(Dictionary<string, string> payload)
    {
        if (payload.TryGetValue("email", out var email))
            LicenseEmail = email;
        if (payload.TryGetValue("license_key", out var key))
            LicenseKey = key;
        if (payload.TryGetValue("token", out var token))
            TrialToken = token;
        CurrentPage = 1;
    }
}
