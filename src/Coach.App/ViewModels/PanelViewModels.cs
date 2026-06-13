using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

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
    [ObservableProperty] private string _selectedPath = "";
    [ObservableProperty] private string _statusMessage = "";

    public ObservableCollection<KnowledgeDocumentViewModel> Documents { get; } = new();

    public event Action<string>? IngestRequested;
    public event Action<string>? DeleteRequested;

    [RelayCommand]
    private void Browse()
    {
        IngestRequested?.Invoke(SelectedPath);
    }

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
}

public sealed partial class HistorySessionViewModel : ObservableObject
{
    [ObservableProperty] private string _name = "";
    [ObservableProperty] private string _dateTime = "";
    [ObservableProperty] private string _source = "";
    [ObservableProperty] private string _score = "";
    [ObservableProperty] private string _sessionDir = "";
}

public sealed partial class HistoryViewModel : ViewModelBase
{
    [ObservableProperty] private string _filter = "all";
    [ObservableProperty] private HistorySessionViewModel? _selectedSession;

    public ObservableCollection<HistorySessionViewModel> Sessions { get; } = new();

    public event Action<string>? OpenSessionRequested;
    public event Action<string>? DeleteSessionRequested;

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
    }
}

public sealed partial class ReviewViewModel : ViewModelBase
{
    [ObservableProperty] private string _summaryText = "";
    [ObservableProperty] private string _feedbackText = "";
    [ObservableProperty] private string _score = "";
    [ObservableProperty] private bool _canExport;
    [ObservableProperty] private bool _invertSpeakers;

    public ObservableCollection<string> Actions { get; } = new();

    public event Action? ExportNotionRequested;
    public event Action? ReprocessRequested;

    [RelayCommand]
    private void ExportNotion() => ExportNotionRequested?.Invoke();

    [RelayCommand]
    private void Reprocess() => ReprocessRequested?.Invoke();
}

public sealed partial class PracticeViewModel : ViewModelBase
{
    [ObservableProperty] private string _company = "";
    [ObservableProperty] private string _role = "";
    [ObservableProperty] private string _language = "en";
    [ObservableProperty] private string _status = "";

    public event Action<Dictionary<string, string>>? StartPracticeRequested;

    [RelayCommand]
    private void StartPractice()
    {
        StartPracticeRequested?.Invoke(new Dictionary<string, string>
        {
            ["company"] = Company,
            ["role"] = Role,
            ["language"] = Language
        });
    }
}

public sealed partial class CareerViewModel : ViewModelBase
{
    [ObservableProperty] private string _cvText = "";
    [ObservableProperty] private string _jobDescription = "";
    [ObservableProperty] private string _resultText = "";
    [ObservableProperty] private string _activeTool = "cv";

    public event Action<Dictionary<string, string>>? CvReshapeRequested;
    public event Action<Dictionary<string, string>>? CoverLetterRequested;
    public event Action<Dictionary<string, string>>? JdMatchRequested;
    public event Action<Dictionary<string, string>>? KeywordOptimizeRequested;
    public event Action<Dictionary<string, string>>? LinkedInOptimizeRequested;

    [RelayCommand]
    private void RunCv() => CvReshapeRequested?.Invoke(BuildPayload());

    [RelayCommand]
    private void RunCoverLetter() => CoverLetterRequested?.Invoke(BuildPayload());

    [RelayCommand]
    private void RunJdMatch() => JdMatchRequested?.Invoke(BuildPayload());

    [RelayCommand]
    private void RunKeywords() => KeywordOptimizeRequested?.Invoke(BuildPayload());

    [RelayCommand]
    private void RunLinkedIn() => LinkedInOptimizeRequested?.Invoke(BuildPayload());

    private Dictionary<string, string> BuildPayload() => new()
    {
        ["cv_text"] = CvText,
        ["job_description"] = JobDescription
    };
}

public sealed partial class SettingsViewModel : ViewModelBase
{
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
    [ObservableProperty] private string _languageHint = "pt";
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

    public IReadOnlyList<string> LanguageOptions { get; } = ["en", "pt", "es", "fr"];
    public IReadOnlyList<string> LlmProviders { get; } =
        ["ollama", "mlx_lm", "openai", "anthropic", "gemini", "groq", "openrouter"];
    public IReadOnlyList<string> TranscriptionProviders { get; } =
        ["local", "openai", "groq", "deepgram"];
    public IReadOnlyList<string> LanguageHints { get; } = ["auto", "en", "pt", "es", "fr"];
    public IReadOnlyList<string> AudioCaptureModes { get; } =
        ["native", "virtual", "mic_only", "auto"];
    public IReadOnlyList<string> RagEmbedProviders { get; } = ["ollama", "mlx"];

    public event Action? SaveRequested;
    public event Action? ClearSessionsRequested;
    public event Action? ClearKnowledgeRequested;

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
        NotionToken = s.NotionToken
    };

    [RelayCommand]
    private void Save() => SaveRequested?.Invoke();

    [RelayCommand]
    private void ClearSessions() => ClearSessionsRequested?.Invoke();

    [RelayCommand]
    private void ClearKnowledge() => ClearKnowledgeRequested?.Invoke();

    public void PrefillActivation(Dictionary<string, string> payload)
    {
        if (payload.TryGetValue("email", out var email))
            LicenseEmail = email;
        if (payload.TryGetValue("license_key", out var key))
            LicenseKey = key;
    }
}

public sealed partial class HelpViewModel : ViewModelBase
{
    [ObservableProperty] private string _helpText = "";
    public override void RefreshStrings() => HelpText = T("help_body");
}

public sealed partial class OverlayViewModel : ViewModelBase
{
    [ObservableProperty] private bool _isVisible;
    [ObservableProperty] private bool _isLive;
    [ObservableProperty] private bool _showEmptyHint = true;

    public ObservableCollection<string> Suggestions { get; } = new();

    public void Show() => IsVisible = true;
    public void Hide() => IsVisible = false;

    public void Clear()
    {
        Suggestions.Clear();
        ShowEmptyHint = true;
    }

    public void AddSuggestions(IEnumerable<string> items)
    {
        foreach (var item in items.Where(s => !string.IsNullOrWhiteSpace(s)))
            Suggestions.Insert(0, item);
        while (Suggestions.Count > 8)
            Suggestions.RemoveAt(Suggestions.Count - 1);
        ShowEmptyHint = Suggestions.Count == 0;
        IsVisible = Suggestions.Count > 0;
    }
}

public sealed partial class OnboardingViewModel : ViewModelBase
{
    [ObservableProperty] private int _currentPage;
    [ObservableProperty] private string _licenseKey = "";
    [ObservableProperty] private string _licenseEmail = "";
    [ObservableProperty] private string _selectedLanguage = "en";

    public int PageCount => 5;

    [RelayCommand]
    private void Next()
    {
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

    public void ApplyActivation(Dictionary<string, string> payload)
    {
        if (payload.TryGetValue("email", out var email))
            LicenseEmail = email;
        if (payload.TryGetValue("license_key", out var key))
            LicenseKey = key;
        CurrentPage = 1;
    }
}
