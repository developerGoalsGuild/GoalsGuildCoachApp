using System.Text.Json;
using Coach.App.DeepLink;
using Coach.App.I18n;
using Coach.App.Services;
using Coach.App.ViewModels;
using Coach.App.Views;
using Coach.Core.Config;
using Coach.Core.Core;
using Coach.Licensing;

namespace Coach.App;

public sealed class ApplicationCoordinator : IAsyncDisposable
{
    private readonly AppComponents _components;
    private readonly UiEventRelay _relay = new();
    private readonly TrayIconService _tray = new();
    private readonly DeepLinkHandler _deepLink;
    private AudioPipelineBridge? _audioBridge;
    private CancellationTokenSource? _backgroundCts;
    private Task? _backgroundTask;
    private Dictionary<string, object?> _lastSummary = new();
    private List<object> _lastActions = [];
    private Dictionary<string, object?> _lastFeedback = new();
    private string? _reviewSessionDir;

    public ApplicationCoordinator(AppComponents components)
    {
        _components = components;
        Strings.SetLanguage(components.Settings.UiLanguage);
        _deepLink = new DeepLinkHandler(components.Settings, HandleActivationDeepLink);
        BuildViewModels();
        WireRelay();
        WireViewModels();
    }

    public MainWindowViewModel MainViewModel { get; private set; } = null!;
    public OverlayViewModel OverlayViewModel { get; private set; } = null!;
    public OnboardingViewModel OnboardingViewModel { get; private set; } = null!;
    public TrayIconService Tray => _tray;
    public DeepLinkHandler DeepLink => _deepLink;
    public AppComponents Components => _components;
    private OverlayWindow? _overlayWindow;

    public void AttachOverlay(OverlayWindow overlay)
    {
        _overlayWindow = overlay;
    }

    private void BuildViewModels()
    {
        var dashboard = new DashboardViewModel();
        var knowledge = new KnowledgeViewModel();
        var history = new HistoryViewModel();
        var review = new ReviewViewModel();
        var practice = new PracticeViewModel();
        var career = new CareerViewModel();
        var settings = SettingsViewModel.FromSettings(_components.Settings);
        var secrets = new FileSecretStore(_components.Settings.DataDir);
        settings.OpenAiApiKey = secrets.GetSecret("OPENAI_API_KEY");
        settings.AnthropicApiKey = secrets.GetSecret("ANTHROPIC_API_KEY");
        settings.GeminiApiKey = secrets.GetSecret("GEMINI_API_KEY");
        settings.GroqApiKey = secrets.GetSecret("GROQ_API_KEY");
        settings.OpenrouterApiKey = secrets.GetSecret("OPENROUTER_API_KEY");
        settings.DeepgramApiKey = secrets.GetSecret("DEEPGRAM_API_KEY");
        settings.NotionToken = secrets.GetSecret("NOTION_TOKEN");
        settings.LicenseKey = secrets.GetSecret("GOALSGUILD_LICENSE_KEY");
        var help = new HelpViewModel();
        help.RefreshStrings();

        MainViewModel = new MainWindowViewModel(
            dashboard, knowledge, history, review, practice, career, settings, help, _relay, _tray);
        OverlayViewModel = new OverlayViewModel();
        OnboardingViewModel = new OnboardingViewModel
        {
            SelectedLanguage = _components.Settings.UiLanguage
        };
    }

    private void WireRelay()
    {
        _relay.Subscribe(_components.EventBus);
        _relay.TranscriptSegment += (text, ts, _, speaker) =>
            MainViewModel.Dashboard.AddTranscriptLine(text, ts, speaker);
        _relay.SuggestionsReady += payload =>
        {
            var tips = ExtractSuggestions(payload);
            foreach (var tip in tips)
                MainViewModel.Dashboard.AddTip(tip);
            OverlayViewModel.AddSuggestions(tips);
        };
        _relay.SummaryReady += payload => { _lastSummary = payload; RefreshReview(); };
        _relay.ActionsReady += payload =>
        {
            if (payload.GetValueOrDefault("actions") is IEnumerable<object> actions)
                _lastActions = actions.ToList();
            RefreshReview();
        };
        _relay.FeedbackReady += payload =>
        {
            _lastFeedback = payload;
            RefreshReview();
            var score = payload.GetValueOrDefault("overall_score")?.ToString() ?? "?";
            _tray.Notify("Interview Feedback", $"Score: {score}/10");
        };
        _relay.DocumentIngested += (_, _) => RefreshRagCount();
        _relay.SessionStarted += _ =>
        {
            UiThread.Post(() =>
            {
                _tray.SetSessionActive(true);
                OverlayViewModel.IsLive = true;
                OverlayViewModel.Show();
                OverlayViewModel.Clear();
                _overlayWindow?.Show();
            });
        };
        _relay.SessionEnded += _ =>
        {
            UiThread.Post(() =>
            {
                _tray.SetSessionActive(false);
                OverlayViewModel.IsLive = false;
                _components.SessionManager.ClearCurrentSession();
            });
        };
        _relay.CvReshapeReady += payload => MainViewModel.Career.ResultText = FormatResult(payload);
        _relay.CoverLetterReady += payload => MainViewModel.Career.ResultText = FormatResult(payload);
        _relay.JdMatchReady += payload => MainViewModel.Career.ResultText = FormatResult(payload);
        _relay.KeywordAnalysisReady += payload => MainViewModel.Career.ResultText = FormatResult(payload);
        _relay.LinkedInOptimizeReady += payload => MainViewModel.Career.ResultText = FormatResult(payload);
    }

    private void WireViewModels()
    {
        MainViewModel.Dashboard.StartSessionRequested += title => _ = StartSessionAsync(title);
        MainViewModel.Dashboard.EndSessionRequested += () => _ = EndSessionAsync();
        MainViewModel.Dashboard.SpeakerSwapRequested += enabled =>
            _components.Pipeline.SetSpeakerSwap(enabled);

        MainViewModel.Knowledge.IngestRequested += path => _ = IngestDocumentAsync(path);
        MainViewModel.Knowledge.DeleteRequested += id => _ = DeleteDocumentAsync(id);

        MainViewModel.History.OpenSessionRequested += dir => LoadHistoricalSession(dir);
        MainViewModel.History.DeleteSessionRequested += dir => _ = DeleteSessionAsync(dir);

        MainViewModel.Review.ExportNotionRequested += () => _tray.Notify("Notion Export", "Notion export is not configured in this build.");
        MainViewModel.Review.ReprocessRequested += () => _tray.Notify("Reprocess", "Reprocess will run when a session directory is selected.");

        MainViewModel.Practice.StartPracticeRequested += setup =>
            _tray.Notify("Practice", $"Practice setup for {setup.GetValueOrDefault("company")} saved.");

        MainViewModel.Career.CvReshapeRequested += payload => _ = RunCareerAsync(_components.CvAgent, payload, EventTopics.CvReshapeReady);
        MainViewModel.Career.CoverLetterRequested += payload => _ = RunCareerAsync(_components.CoverLetterAgent, payload, EventTopics.CoverLetterReady);
        MainViewModel.Career.JdMatchRequested += payload => _ = RunCareerAsync(_components.MatchAgent, payload, EventTopics.JdMatchReady);
        MainViewModel.Career.KeywordOptimizeRequested += payload => _ = RunCareerAsync(_components.KeywordAgent, payload, EventTopics.KeywordAnalysisReady);
        MainViewModel.Career.LinkedInOptimizeRequested += payload => _ = RunCareerAsync(_components.LinkedInAgent, payload, EventTopics.LinkedInOptimizeReady);

        MainViewModel.Settings.SaveRequested += SaveSettings;
        MainViewModel.Settings.ClearSessionsRequested += () => _ = ClearSessionsAsync();
        MainViewModel.Settings.ClearKnowledgeRequested += () => _ = ClearKnowledgeAsync();
    }

    public async Task InitializeAsync()
    {
        _deepLink.Install();
        _deepLink.ParseArgvActivation();
        RefreshRagCount();
        await _components.LicenseService.ValidateOrRaiseAsync();
        StartBackgroundServices();
        var ready = _components.Settings.AppStoreEdition
            ? "Ready. Start a session from the dashboard."
            : _components.Settings.CallMonitoringEnabled
                ? Strings.T("status_ready")
                : "Ready. Start a session from the dashboard when needed.";
        _tray.Notify(Strings.T("app_name"), ready);
    }

    public bool ShouldShowOnboarding() =>
        !File.Exists(Path.Combine(_components.Settings.DataDir, ".onboarded"));

    public void CompleteOnboarding()
    {
        try
        {
            File.WriteAllText(Path.Combine(_components.Settings.DataDir, ".onboarded"), "1");
        }
        catch
        {
        }
    }

    private void StartBackgroundServices()
    {
        _backgroundCts = new CancellationTokenSource();
        _backgroundTask = Task.Run(() => RunBackgroundAsync(_backgroundCts.Token));
    }

    private async Task RunBackgroundAsync(CancellationToken cancellationToken)
    {
        try
        {
            var docsTask = _components.DocsWatcher is not null
                ? Task.Run(async () =>
                {
                    await _components.DocsWatcher.ScanAndIngestAsync(cancellationToken);
                    await _components.DocsWatcher.WatchAsync(cancellationToken);
                }, cancellationToken)
                : Task.CompletedTask;

            var heartbeatTask = _components.LicenseService.HeartbeatForeverAsync(cancellationToken);
            await Task.WhenAll(docsTask, heartbeatTask);
        }
        catch (OperationCanceledException)
        {
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("license", StringComparison.OrdinalIgnoreCase))
        {
            UiThread.Post(() =>
            {
                _tray.Notify("License ended", "Please re-activate GoalsGuild Coach.");
                MainViewModel.NavigateTo("settings");
            });
        }
        catch (Exception ex)
        {
            CrashLogger.Log(ex, "RunBackgroundAsync");
        }
    }

    private async Task StartSessionAsync(string title)
    {
        if (!CheckLicenseOrNotify())
            return;

        var session = await _components.SessionManager.StartSessionAsync(CallSource.Manual, title)
            .ConfigureAwait(false);
        if (session is null)
            return;

        UiThread.Post(() => MainViewModel.Dashboard.OnSessionStarted());

        _audioBridge = new AudioPipelineBridge();
        _components.Pipeline.SetSession(session);
        _components.Pipeline.SetSpeakerSwap(_components.Settings.SpeakerSwap);

        var captureOk = await _components.CaptureSelection.Capture
            .StartAsync(_audioBridge.FrameWriter, CancellationToken.None)
            .ConfigureAwait(false);

        if (!captureOk)
        {
            await _components.SessionManager.EndSessionAsync().ConfigureAwait(false);
            UiThread.Post(() => MainViewModel.Dashboard.OnSessionEnded());
            _tray.Notify("Recording failed", "Could not start audio capture.");
            await _audioBridge.DisposeAsync();
            _audioBridge = null;
            return;
        }

        await _components.Pipeline.StartAsync(_audioBridge.PipelineReader).ConfigureAwait(false);
    }

    private async Task EndSessionAsync()
    {
        await _components.Pipeline.StopAsync().ConfigureAwait(false);
        await _components.CaptureSelection.Capture.StopAsync().ConfigureAwait(false);
        if (_audioBridge is not null)
        {
            await _audioBridge.DisposeAsync();
            _audioBridge = null;
        }

        await _components.SessionManager.EndSessionAsync().ConfigureAwait(false);
        UiThread.Post(() => MainViewModel.Dashboard.OnSessionEnded());
        _tray.Notify("Session Ended", "Generating summary & feedback…");
    }

    private async Task IngestDocumentAsync(string path)
    {
        if (!CheckLicenseOrNotify())
            return;

        try
        {
            var result = await _components.Ingestor.IngestAsync(path).ConfigureAwait(false);
            _tray.Notify("Document Ingested", $"{result.Filename} — {result.Chunks} chunks");
            RefreshDocuments();
        }
        catch (Exception ex)
        {
            _tray.Notify("Ingest Failed", ex.Message);
        }
    }

    private async Task DeleteDocumentAsync(string docId)
    {
        await _components.Ingestor.DeleteAsync(docId).ConfigureAwait(false);
        RefreshDocuments();
        RefreshRagCount();
    }

    private void RefreshDocuments()
    {
        MainViewModel.Knowledge.Documents.Clear();
        foreach (var doc in _components.Ingestor.ListDocuments())
        {
            MainViewModel.Knowledge.Documents.Add(new KnowledgeDocumentViewModel
            {
                DocId = doc.DocId,
                Filename = doc.Filename,
                Type = Path.GetExtension(doc.Filename).TrimStart('.'),
                Chunks = 0
            });
        }
    }

    private void RefreshRagCount()
    {
        try
        {
            var count = _components.Ingestor.ListDocuments().Count;
            MainViewModel.Dashboard.RagCount = count;
            MainViewModel.Dashboard.StatusText = Strings.T("dashboard_rag_count", count);
        }
        catch
        {
        }
    }

    private void RefreshReview()
    {
        MainViewModel.Review.SummaryText = _lastSummary.GetValueOrDefault("summary")?.ToString()
            ?? _lastSummary.GetValueOrDefault("text")?.ToString()
            ?? JsonSerializer.Serialize(_lastSummary, new JsonSerializerOptions { WriteIndented = true });
        MainViewModel.Review.Score = _lastFeedback.GetValueOrDefault("overall_score")?.ToString() ?? "";
        MainViewModel.Review.FeedbackText = _lastFeedback.GetValueOrDefault("summary")?.ToString()
            ?? JsonSerializer.Serialize(_lastFeedback, new JsonSerializerOptions { WriteIndented = true });
        MainViewModel.Review.Actions.Clear();
        foreach (var action in _lastActions)
            MainViewModel.Review.Actions.Add(action.ToString() ?? "");
        MainViewModel.Review.CanExport = _lastSummary.Count > 0;
    }

    private void LoadHistoricalSession(string sessionDir)
    {
        _reviewSessionDir = sessionDir;
        var manifestPath = Path.Combine(sessionDir, "manifest.json");
        if (!File.Exists(manifestPath))
            return;

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(manifestPath));
            var root = doc.RootElement;
            _lastSummary = JsonElementToDict(root.TryGetProperty("summary", out var s) ? s : default);
            _lastFeedback = JsonElementToDict(root.TryGetProperty("feedback", out var f) ? f : default);
            _lastActions = root.TryGetProperty("actions", out var a) && a.ValueKind == JsonValueKind.Array
                ? a.EnumerateArray().Select(e => (object)e.ToString()!).ToList()
                : [];
            RefreshReview();
            MainViewModel.NavigateTo("review");
        }
        catch
        {
        }
    }

    private async Task DeleteSessionAsync(string sessionDir)
    {
        try
        {
            if (Directory.Exists(sessionDir))
            {
                Directory.Delete(sessionDir, recursive: true);
                _tray.Notify("Session deleted", Path.GetFileName(sessionDir));
            }
        }
        catch (Exception ex)
        {
            _tray.Notify("Delete failed", ex.Message);
        }

        await Task.CompletedTask;
    }

    private async Task ClearSessionsAsync()
    {
        var dir = _components.Settings.SessionsDir;
        if (!Directory.Exists(dir))
            return;
        var count = 0;
        foreach (var d in Directory.GetDirectories(dir))
        {
            Directory.Delete(d, recursive: true);
            count++;
        }

        _tray.Notify("Sessions cleared", $"{count} session(s) deleted.");
        await Task.CompletedTask;
    }

    private async Task ClearKnowledgeAsync()
    {
        foreach (var doc in _components.Ingestor.ListDocuments())
            await _components.Ingestor.DeleteAsync(doc.DocId).ConfigureAwait(false);
        RefreshDocuments();
        RefreshRagCount();
        _tray.Notify("Knowledge base cleared", "All documents removed.");
    }

    private void SaveSettings()
    {
        var vm = MainViewModel.Settings;
        var overrides = new Dictionary<string, string>
        {
            ["UI_LANGUAGE"] = vm.UiLanguage,
            ["SPEAKER_SWAP"] = vm.SpeakerSwap ? "1" : "0",
            ["CALL_MONITORING_ENABLED"] = vm.CallMonitoring ? "1" : "0",
            ["LLM_PROVIDER"] = vm.LlmProvider,
            ["LLM_MODEL"] = vm.LlmModel,
            ["OLLAMA_BASE_URL"] = vm.OllamaBaseUrl,
            ["TRANSCRIPTION_PROVIDER"] = vm.TranscriptionProvider,
            ["TRANSCRIPTION_MODEL"] = vm.TranscriptionModel,
            ["WHISPER_MODEL"] = vm.WhisperModel,
            ["LANGUAGE_HINT"] = vm.LanguageHint,
            ["AUDIO_CAPTURE_MODE"] = vm.AudioCaptureMode,
            ["BLACKHOLE_DEVICE_NAME"] = vm.BlackholeDeviceName,
            ["RAG_EMBED_PROVIDER"] = vm.RagEmbedProvider,
            ["TRANSCRIPTION_SEGMENT_DURATION"] = vm.TranscriptionSegmentDuration.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["TRANSCRIPTION_OVERLAP_DURATION"] = vm.TranscriptionOverlapDuration.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["SUGGESTION_INTERVAL"] = vm.SuggestionInterval.ToString(),
            ["ENGAGEMENT_WEEKLY_GOAL"] = vm.EngagementWeeklyGoal.ToString()
        };

        var secrets = new FileSecretStore(_components.Settings.DataDir);
        secrets.SetSecret("OPENAI_API_KEY", vm.OpenAiApiKey);
        secrets.SetSecret("ANTHROPIC_API_KEY", vm.AnthropicApiKey);
        secrets.SetSecret("GEMINI_API_KEY", vm.GeminiApiKey);
        secrets.SetSecret("GROQ_API_KEY", vm.GroqApiKey);
        secrets.SetSecret("OPENROUTER_API_KEY", vm.OpenrouterApiKey);
        secrets.SetSecret("DEEPGRAM_API_KEY", vm.DeepgramApiKey);
        secrets.SetSecret("NOTION_TOKEN", vm.NotionToken);
        if (!string.IsNullOrWhiteSpace(vm.LicenseKey))
            secrets.SetSecret("GOALSGUILD_LICENSE_KEY", vm.LicenseKey);

        Settings.WriteEnvFile(overrides);
        Settings.RefreshRuntimeSettings(_components.Settings);
        ApplySecretsFromStore(_components.Settings, secrets);
        Strings.SetLanguage(_components.Settings.UiLanguage);
        MainViewModel.RetranslateUi();
        _components.Pipeline.SetSpeakerSwap(_components.Settings.SpeakerSwap);
        vm.StatusMessage = Strings.T("settings_saved");
        _tray.Notify(Strings.T("settings_title"), vm.StatusMessage);
    }

    private static void ApplySecretsFromStore(Coach.Core.Config.Settings settings, FileSecretStore secrets)
    {
        settings.OpenAiApiKey = secrets.GetSecret("OPENAI_API_KEY");
        settings.AnthropicApiKey = secrets.GetSecret("ANTHROPIC_API_KEY");
        settings.GeminiApiKey = secrets.GetSecret("GEMINI_API_KEY");
        settings.GroqApiKey = secrets.GetSecret("GROQ_API_KEY");
        settings.OpenRouterApiKey = secrets.GetSecret("OPENROUTER_API_KEY");
        settings.DeepgramApiKey = secrets.GetSecret("DEEPGRAM_API_KEY");
        settings.NotionToken = secrets.GetSecret("NOTION_TOKEN");
    }

    private void HandleActivationDeepLink(Dictionary<string, string> payload)
    {
        MainViewModel.Settings.PrefillActivation(payload);
        OnboardingViewModel.ApplyActivation(payload);
        MainViewModel.NavigateTo("settings");
    }

    private bool CheckLicenseOrNotify()
    {
        try
        {
            LicenseGuard.AssertLicensed(_components.Settings);
            return true;
        }
        catch
        {
            _tray.Notify("Activate GoalsGuild Coach", "A valid license or trial is required.");
            MainViewModel.NavigateTo("settings");
            return false;
        }
    }

    private async Task RunCareerAsync<TAgent>(TAgent? agent, Dictionary<string, string> payload, string topic)
        where TAgent : class
    {
        if (!CheckLicenseOrNotify() || agent is null)
            return;

        _tray.Notify("Career Tools", "Running…");
        await Task.CompletedTask;
    }

    private static IEnumerable<string> ExtractSuggestions(Dictionary<string, object?> payload)
    {
        if (payload.TryGetValue("suggestions", out var raw) && raw is IEnumerable<object> list)
            return list.Select(x => x.ToString() ?? "").Where(s => !string.IsNullOrWhiteSpace(s));

        if (payload.TryGetValue("identified_question", out var q) && q is not null)
            return [q.ToString()!];

        return [];
    }

    private static string FormatResult(Dictionary<string, object?> payload)
    {
        if (payload.ContainsKey("__error__"))
            return payload["__error__"]?.ToString() ?? "Error";
        return JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true });
    }

    private static Dictionary<string, object?> JsonElementToDict(JsonElement element)
    {
        if (element.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
            return new Dictionary<string, object?>();

        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, object?>>(element.GetRawText())
                ?? new Dictionary<string, object?>();
        }
        catch
        {
            return new Dictionary<string, object?> { ["text"] = element.ToString() };
        }
    }

    public async ValueTask DisposeAsync()
    {
        _backgroundCts?.Cancel();
        if (_backgroundTask is not null)
        {
            try
            {
                await _backgroundTask;
            }
            catch (OperationCanceledException)
            {
            }
        }

        await _components.Pipeline.StopAsync();
        await _components.CaptureSelection.Capture.StopAsync();
        if (_audioBridge is not null)
            await _audioBridge.DisposeAsync();
        _deepLink.Dispose();
        _tray.Dispose();
        await _components.DisposeAsync();
    }
}
