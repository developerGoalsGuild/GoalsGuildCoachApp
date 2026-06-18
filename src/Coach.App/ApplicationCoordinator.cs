using System.Text.Json;
using Avalonia.Controls;
using Coach.Agents;
using Coach.Agents.Practice;
using Coach.App.DeepLink;
using Coach.App.I18n;
using Coach.App.Services;
using Coach.App.ViewModels;
using Coach.App.Views;
using Coach.Audio;
using Coach.Core.Config;
using Coach.Core.Core;
using Coach.Core.Engagement;
using Coach.Core.Outputs;
using Coach.Licensing;
using Coach.Agents.Career;
using Coach.Rag.Ingestion;
using Coach.Transcription;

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
    private CallDetector? _callDetector;
    private bool _autoDetectedSession;
    private PracticeFlowController _practiceFlow = new();
    private PracticeSession? _practiceSession;
    private PracticeWindow? _practiceWindow;
    private PracticeWindowViewModel? _practiceWindowVm;
    private PracticeRecordingService? _practiceRecorder;
    private string? _pendingPracticeAudioPath;
    private double _pendingPracticeDuration;
    private Dictionary<string, object?>? _currentPracticeQuestion;
    private bool _practiceActive;
    private bool _endingSession;
    private Avalonia.Visual? _mainVisual;
    private Window? MainWindow => _mainVisual as Window ?? TopLevel.GetTopLevel(_mainVisual) as Window;
    private readonly EngagementStore _engagementStore = new();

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

    public void AttachMainVisual(Avalonia.Visual visual) => _mainVisual = visual;

    public void AttachOverlay(OverlayWindow overlay)
    {
        _overlayWindow = overlay;
        OverlayViewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(OverlayViewModel.IsVisible))
                return;
            UiThread.Post(() =>
            {
                if (OverlayViewModel.IsVisible)
                    _overlayWindow?.Show();
                else
                    _overlayWindow?.Hide();
            });
        };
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
        MainViewModel.RetranslateUi();
        OverlayViewModel = new OverlayViewModel();
        OverlayViewModel.RefreshStrings();
        OnboardingViewModel = new OnboardingViewModel
        {
            SelectedLanguage = _components.Settings.UiLanguage
        };
        OnboardingViewModel.RefreshStrings();
    }

    private void WireRelay()
    {
        _relay.Subscribe(_components.EventBus);
        _relay.TranscriptSegment += (text, ts, _, speaker) =>
            MainViewModel.Dashboard.AddTranscriptLine(text, ts, speaker);
        _relay.SuggestionsReady += payload =>
        {
            var separator = DateTime.Now.ToString("HH:mm:ss");
            var cards = OverlaySuggestionParser.ParseBatch(payload, $"── {separator} ──");
            var tips = cards.Select(OverlaySuggestionParser.FormatForDashboard).ToList();
            foreach (var tip in tips)
                MainViewModel.Dashboard.AddTip(tip);
            OverlayViewModel.AddSuggestions(cards);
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
        _relay.StatusChanged += (status, detail, _, _) =>
        {
            if (status == "review")
            {
                UiThread.Post(() =>
                {
                    RefreshHistory();
                    if (!string.IsNullOrWhiteSpace(detail))
                        _tray.Notify("Session saved", detail);
                });
            }
        };
        _relay.DocumentIngested += (_, _) => RefreshRagCount();
        _relay.SessionStarted += _ =>
        {
            UiThread.Post(() =>
            {
                _tray.SetSessionActive(true);
                OverlayViewModel.IsLive = true;
                OverlayViewModel.IsMinimized = false;
                OverlayViewModel.Show();
                OverlayViewModel.Clear();
            });
        };
        _relay.SessionEnded += _ =>
        {
            UiThread.Post(() =>
            {
                _tray.SetSessionActive(false);
                OverlayViewModel.IsLive = false;
                OverlayViewModel.ScheduleDelayedHide(TimeSpan.FromMinutes(2));
                _components.SessionManager.ClearCurrentSession();
                MainViewModel.Review.IsProcessing = true;
            });
        };
        _relay.CvReshapeReady += payload => UiThread.Post(() => ShowCareerResult(Strings.T("career_result_cv"), payload));
        _relay.CoverLetterReady += payload => UiThread.Post(() => ShowCareerResult(Strings.T("career_result_cover_letter"), payload));
        _relay.JdMatchReady += payload => UiThread.Post(() => ShowCareerResult(Strings.T("career_result_match"), payload));
        _relay.KeywordAnalysisReady += payload => UiThread.Post(() => ShowCareerResult(Strings.T("career_result_keywords"), payload));
        _relay.LinkedInOptimizeReady += payload => UiThread.Post(() => ShowCareerResult(Strings.T("career_result_linkedin"), payload));
    }

    private void WireViewModels()
    {
        MainViewModel.Dashboard.StartSessionRequested += title => _ = StartSessionAsync(title);
        MainViewModel.Dashboard.EndSessionRequested += () => _ = EndSessionAsync();
        MainViewModel.Dashboard.ExportWeeklyDigestRequested += () => _ = ExportWeeklyDigestAsync();
        MainViewModel.Dashboard.SpeakerSwapRequested += enabled =>
            _components.Pipeline.SetSpeakerSwap(enabled);

        MainViewModel.Knowledge.IngestRequested += path => _ = IngestDocumentAsync(path);
        MainViewModel.Knowledge.BrowseRequested += () => _ = BrowseKnowledgeFileAsync();
        MainViewModel.Knowledge.DeleteRequested += id => _ = DeleteDocumentAsync(id);

        MainViewModel.History.OpenSessionRequested += dir => LoadHistoricalSession(dir);
        MainViewModel.History.DeleteSessionRequested += dir => _ = DeleteSessionAsync(dir);

        MainViewModel.Review.ExportNotionRequested += () => _ = ExportNotionAsync();
        MainViewModel.Review.ReprocessRequested += () => _ = ReprocessSessionAsync();
        MainViewModel.Review.ExportIcalRequested += () => _ = ExportIcalAsync();
        MainViewModel.Review.OpenFolderRequested += () => DesktopShell.OpenFolder(_reviewSessionDir);
        MainViewModel.Review.ActionStatusChanged += OnReviewActionStatusChanged;
        MainViewModel.Review.SaveReflectionRequested += SaveReflection;

        MainViewModel.Practice.StartPracticeRequested += setup => _ = RunPracticeAsync(setup);
        MainViewModel.Practice.BrowseCvRequested += () => _ = BrowsePracticeCvFileAsync();

        MainViewModel.Career.CvReshapeRequested += payload => _ = RunCareerAsync(_components.CvAgent, payload, EventTopics.CvReshapeReady);
        MainViewModel.Career.CoverLetterRequested += payload => _ = RunCareerAsync(_components.CoverLetterAgent, payload, EventTopics.CoverLetterReady);
        MainViewModel.Career.JdMatchRequested += payload => _ = RunCareerAsync(_components.MatchAgent, payload, EventTopics.JdMatchReady);
        MainViewModel.Career.KeywordOptimizeRequested += payload => _ = RunCareerAsync(_components.KeywordAgent, payload, EventTopics.KeywordAnalysisReady);
        MainViewModel.Career.LinkedInOptimizeRequested += payload => _ = RunCareerAsync(_components.LinkedInAgent, payload, EventTopics.LinkedInOptimizeReady);
        MainViewModel.Career.BrowseCvRequested += () => _ = BrowseCareerCvFileAsync();
        MainViewModel.Career.ExportRequested += format => _ = ExportCareerResultAsync(format);

        MainViewModel.Settings.SaveRequested += SaveSettings;
        MainViewModel.Settings.ClearSessionsRequested += () => _ = ClearSessionsAsync();
        MainViewModel.Settings.ClearKnowledgeRequested += () => _ = ClearKnowledgeAsync();
        MainViewModel.Settings.ActivateLicenseRequested += () => _ = ActivateLicenseAsync();
        MainViewModel.Settings.ActivateTrialRequested += () => _ = ActivateTrialAsync();
        MainViewModel.Settings.TestLlmRequested += () => _ = TestLlmAsync();
        MainViewModel.Settings.TestSttRequested += () => _ = TestSttAsync();
        MainViewModel.HistoryPanelActivated += RefreshHistory;

        WirePanelHelp(MainViewModel.Dashboard);
        WirePanelHelp(MainViewModel.Knowledge);
        WirePanelHelp(MainViewModel.History);
        WirePanelHelp(MainViewModel.Review);
        WirePanelHelp(MainViewModel.Practice);
        WirePanelHelp(MainViewModel.Career);
        WirePanelHelp(MainViewModel.Settings);

        OnboardingViewModel.ActivateLicenseRequested += () => _ = ActivateOnboardingLicenseAsync();
        OnboardingViewModel.ActivateTrialRequested += () => _ = ActivateOnboardingTrialAsync();
        OnboardingViewModel.RunPrereqChecksRequested += () => _ = RunOnboardingPrereqChecksAsync();
    }

    private void WirePanelHelp(ViewModelBase vm) =>
        vm.HelpRequested += topic => _ = ShowPanelHelpAsync(topic);

    private async Task ShowPanelHelpAsync(string topicKey) =>
        await PanelHelpService.ShowAsync(MainWindow, topicKey).ConfigureAwait(true);

    public async Task InitializeAsync()
    {
        _deepLink.Install();
        _deepLink.ParseArgvActivation();
        RefreshRagCount();
        RefreshHistory();
        RefreshLicenseStatus();
        await _components.LicenseService.ValidateOrRaiseAsync();
        StartBackgroundServices();
        SyncCallMonitoring();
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

        MainViewModel.Settings.UiLanguage = OnboardingViewModel.SelectedLanguage;
        MainViewModel.Settings.LanguageHint = OnboardingViewModel.SelectedLanguage;
        Settings.WriteEnvFile(new Dictionary<string, string>
        {
            ["UI_LANGUAGE"] = OnboardingViewModel.SelectedLanguage,
            ["LANGUAGE_HINT"] = OnboardingViewModel.SelectedLanguage
        });
        Settings.RefreshRuntimeSettings(_components.Settings);
        MainViewModel.Settings.UiLanguage = _components.Settings.UiLanguage;
        MainViewModel.Settings.LanguageHint = _components.Settings.LanguageHint;
        Strings.SetLanguage(_components.Settings.UiLanguage);
        MainViewModel.RetranslateUi();
        OnboardingViewModel.RefreshStrings();
        OverlayViewModel.RefreshStrings();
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

        if (_components.CaptureSelection.IsDemo && DevTestAudio.ResolvePath() is { } testAudio)
        {
            _tray.Notify("Dev test audio", $"Replaying {Path.GetFileName(testAudio)}");
        }

        await _components.Pipeline.StartAsync(_audioBridge.PipelineReader).ConfigureAwait(false);
    }

    private async Task EndSessionAsync()
    {
        if (_endingSession)
            return;

        _endingSession = true;
        UiThread.Post(() =>
        {
            MainViewModel.NotifySessionEnded();
            OverlayViewModel.IsLive = false;
            OverlayViewModel.CancelDelayedHide();
            _tray.SetSessionActive(false);
        });

        try
        {
            await ShutdownCapturePipelineAsync().ConfigureAwait(false);
            await _components.SessionManager.EndSessionAsync().ConfigureAwait(false);
            _tray.Notify("Session Ended", "Generating summary & feedback…");
        }
        catch (Exception ex)
        {
            CrashLogger.Log(ex, "EndSessionAsync");
            _tray.Notify("Session Ended", ex.Message);
        }
        finally
        {
            _components.SessionManager.ClearCurrentSession();
            _autoDetectedSession = false;
            _endingSession = false;
        }
    }

    private async Task ShutdownCapturePipelineAsync()
    {
        try
        {
            await _components.CaptureSelection.Capture.StopAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            CrashLogger.Log(ex, "Capture.StopAsync");
        }

        if (_audioBridge is not null)
        {
            try
            {
                await _audioBridge.DisposeAsync();
            }
            catch (Exception ex)
            {
                CrashLogger.Log(ex, "AudioPipelineBridge.DisposeAsync");
            }

            _audioBridge = null;
        }

        try
        {
            await _components.Pipeline.StopAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            CrashLogger.Log(ex, "Pipeline.StopAsync");
        }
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
                Chunks = doc.ChunkCount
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

    private void RefreshHistory()
    {
        MainViewModel.History.Load(
            _components.Settings.SessionsDir,
            _components.Settings.EngagementWeeklyGoal);
        var snapshot = Coach.Core.Engagement.EngagementMetrics.ComputeEngagementSnapshot(
            _components.Settings.SessionsDir,
            _components.Settings.EngagementWeeklyGoal);
        MainViewModel.Dashboard.UpdateEngagement(snapshot);
    }

    private void RefreshReview()
    {
        MainViewModel.Review.SummaryText = ReviewContentHelper.FormatSummaryText(_lastSummary);
        MainViewModel.Review.Score = _lastFeedback.GetValueOrDefault("overall_score")?.ToString() ?? "";
        MainViewModel.Review.FeedbackText = ReviewContentHelper.FormatFeedbackText(_lastFeedback);

        var actionDicts = ReviewContentHelper.NormalizeActions(_lastActions);
        _lastActions = actionDicts.Cast<object>().ToList();
        MainViewModel.Review.SetActionItems(actionDicts.Select(ReviewActionViewModel.FromDictionary));
        MainViewModel.Review.SetQuestions(ReviewContentHelper.BuildQuestions(_reviewSessionDir, _lastFeedback));

        MainViewModel.Review.CanExport = _lastSummary.Count > 0;
        MainViewModel.Review.CanReprocess = !string.IsNullOrWhiteSpace(_reviewSessionDir)
            && File.Exists(Path.Combine(_reviewSessionDir, "transcript.txt"));
        MainViewModel.Review.CanOpenFolder = !string.IsNullOrWhiteSpace(_reviewSessionDir)
            && Directory.Exists(_reviewSessionDir);

        var (wentBetter, changeNext, reflectionEnabled) = ReviewContentHelper.LoadReflection(_reviewSessionDir);
        MainViewModel.Review.LoadReflection(wentBetter, changeNext, reflectionEnabled);

        if (_lastFeedback.Count > 0 || _lastSummary.Count > 0)
            MainViewModel.Review.IsProcessing = false;
    }

    private void SaveReflection()
    {
        if (string.IsNullOrWhiteSpace(_reviewSessionDir))
            return;

        var actionDicts = ReviewContentHelper.NormalizeActions(_lastActions);
        var reflection = new Dictionary<string, object?>
        {
            ["went_better"] = MainViewModel.Review.WentBetterText.Trim(),
            ["change_next"] = MainViewModel.Review.ChangeNextText.Trim()
        };
        var saved = _engagementStore.SaveManifestActionsAndMetadata(
            _reviewSessionDir,
            actionDicts,
            new Dictionary<string, object?>
            {
                ["engagement"] = new Dictionary<string, object?> { ["reflection"] = reflection }
            });
        MainViewModel.Review.ReflectionStatus = saved
            ? Strings.T("review_reflection_saved")
            : Strings.T("career_export_failed");
    }

    private async Task ExportWeeklyDigestAsync()
    {
        var snapshot = Coach.Core.Engagement.EngagementMetrics.ComputeEngagementSnapshot(
            _components.Settings.SessionsDir,
            _components.Settings.EngagementWeeklyGoal);
        var markdown = Coach.Core.Engagement.EngagementMetrics.BuildWeeklyDigestMarkdown(
            snapshot,
            _components.Settings.SessionsDir,
            DateOnly.FromDateTime(DateTime.Today),
            Strings.T("dashboard_digest_title"));
        var defaultName = $"Weekly_digest_{DateTime.Today:yyyy-MM-dd}.md";
        var path = await DesktopShell.PickSaveFileAsync(
            _mainVisual,
            Strings.T("dashboard_export_weekly_digest"),
            defaultName,
            "*.md").ConfigureAwait(true);
        if (string.IsNullOrWhiteSpace(path))
            return;

        try
        {
            await File.WriteAllTextAsync(path, markdown).ConfigureAwait(true);
            _tray.Notify(Strings.T("dashboard_title"), Strings.T("dashboard_digest_exported", Path.GetFileName(path)));
        }
        catch (Exception ex)
        {
            _tray.Notify(Strings.T("dashboard_title"), ex.Message);
        }
    }

    private void OnReviewActionStatusChanged(int index, string status)
    {
        var actionDicts = ReviewContentHelper.NormalizeActions(_lastActions);
        if (index < 0 || index >= actionDicts.Count)
            return;

        actionDicts[index]["status"] = status;
        _lastActions = actionDicts.Cast<object>().ToList();

        if (!string.IsNullOrWhiteSpace(_reviewSessionDir))
            _engagementStore.SaveManifestActionsAndMetadata(_reviewSessionDir, actionDicts);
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
            _lastActions = LoadActionsFromSession(root, sessionDir);
            RefreshReview();
            MainViewModel.NavigateTo("review");
        }
        catch
        {
        }
    }

    private static List<object> LoadActionsFromSession(JsonElement manifestRoot, string sessionDir)
    {
        if (manifestRoot.TryGetProperty("actions", out var actionsEl) &&
            actionsEl.ValueKind == JsonValueKind.Array)
        {
            var fromManifest = actionsEl.EnumerateArray()
                .Where(e => e.ValueKind == JsonValueKind.Object)
                .Select(e => (object)JsonElementToDict(e))
                .ToList();
            if (fromManifest.Count > 0)
                return fromManifest;
        }

        var tasksPath = Path.Combine(sessionDir, "tasks.json");
        if (!File.Exists(tasksPath))
            return [];

        try
        {
            using var tasksDoc = JsonDocument.Parse(File.ReadAllText(tasksPath));
            if (!tasksDoc.RootElement.TryGetProperty("actions", out var tasksActions) ||
                tasksActions.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            return tasksActions.EnumerateArray()
                .Where(e => e.ValueKind == JsonValueKind.Object)
                .Select(e => (object)JsonElementToDict(e))
                .ToList();
        }
        catch
        {
            return [];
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
                RefreshHistory();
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
        RefreshHistory();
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
            ["ENGAGEMENT_WEEKLY_GOAL"] = vm.EngagementWeeklyGoal.ToString(),
            ["NOTION_DEFAULT_PAGE_ID"] = vm.NotionPageId,
            ["NOTION_DEFAULT_DATABASE_ID"] = vm.NotionDatabaseId,
            ["ONLINE_EVAL_MODEL"] = vm.OnlineEvalModel,
            ["POSTCALL_EVAL_MODEL"] = vm.PostcallEvalModel,
            ["AGGREGATE_DEVICE_NAME"] = vm.AggregateDeviceName,
            ["OLLAMA_EMBED_MODEL"] = vm.OllamaEmbedModel,
            ["MLX_LM_MAX_TOKENS"] = vm.MlxLmMaxTokens.ToString(),
            ["MLX_EMBED_MODEL"] = vm.MlxEmbedModel,
            ["MLX_EMBED_MAX_LENGTH"] = vm.MlxEmbedMaxLength.ToString(),
            ["OPENAI_BASE_URL"] = vm.OpenAiBaseUrl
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
        RebuildTranscriptionEngineIfNeeded();
        Strings.SetLanguage(_components.Settings.UiLanguage);
        MainViewModel.RetranslateUi();
        OnboardingViewModel.RefreshStrings();
        OverlayViewModel.RefreshStrings();
        _components.Pipeline.SetSpeakerSwap(_components.Settings.SpeakerSwap);
        SyncCallMonitoring();
        RefreshLicenseStatus();
        vm.StatusMessage = Strings.T("settings_saved");
        _tray.Notify(Strings.T("settings_title"), vm.StatusMessage);
    }

    private void RebuildTranscriptionEngineIfNeeded()
    {
        var settings = _components.Settings;
        var provider = (settings.TranscriptionProvider ?? "local").Trim().ToLowerInvariant();
        var customModel = settings.TranscriptionModel?.Trim() ?? "";
        var localModel = string.IsNullOrWhiteSpace(customModel) ? settings.WhisperModel : customModel;
        var language = string.IsNullOrWhiteSpace(settings.LanguageHint) ? "auto" : settings.LanguageHint;

        if (provider == "local"
            && _components.TranscriptionEngine is WhisperNetEngine current
            && string.Equals(current.ModelName, localModel, StringComparison.OrdinalIgnoreCase)
            && string.Equals(current.LanguageHint, language, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        try
        {
            var engine = TranscriptionFactory.Create(BuildTranscriptionSettings(settings));
            if (_components.TranscriptionEngine is IDisposable disposable)
                disposable.Dispose();
            _components.TranscriptionEngine = engine;
            _components.Pipeline.SetEngine(engine);
            _ = Task.Run(() => engine.Load());
        }
        catch
        {
        }
    }

    private static TranscriptionSettings BuildTranscriptionSettings(Settings settings) =>
        new()
        {
            TranscriptionProvider = settings.TranscriptionProvider,
            TranscriptionModel = settings.TranscriptionModel,
            WhisperModel = settings.WhisperModel,
            LanguageHint = settings.LanguageHint,
            OpenAiApiKey = settings.OpenAiApiKey,
            OpenAiBaseUrl = settings.OpenAiBaseUrl,
            GroqApiKey = settings.GroqApiKey,
            DeepgramApiKey = settings.DeepgramApiKey,
            ModelDirectory = Path.Combine(settings.DataDir, "models")
        };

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

    private async Task RunCareerAsync(BaseAgent? agent, Dictionary<string, string> payload, string topic)
    {
        if (!CheckLicenseOrNotify() || agent is null)
            return;

        UiThread.Post(() =>
        {
            MainViewModel.Career.IsRunning = true;
            MainViewModel.Career.ResultText = Strings.T("career_generating");
        });
        _tray.Notify("Career Tools", "Running…");

        try
        {
            var context = payload.ToDictionary(kv => kv.Key, kv => (object?)kv.Value);
            context["language"] = _components.Settings.UiLanguage;
            var result = await agent.RunAsync(context).ConfigureAwait(false);
            await _components.EventBus.PublishAsync(topic, result).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            UiThread.Post(() => MainViewModel.Career.ResultText = ex.Message);
            _tray.Notify("Career Tools", ex.Message);
        }
        finally
        {
            UiThread.Post(() => MainViewModel.Career.IsRunning = false);
        }
    }

    private void SyncCallMonitoring()
    {
        var enabled = !_components.Settings.AppStoreEdition && _components.Settings.CallMonitoringEnabled;
        if (!enabled)
        {
            if (_callDetector is not null)
                _ = _callDetector.StopAsync();
            _callDetector = null;
            return;
        }

        if (_callDetector is not null)
            return;

        _callDetector = new CallDetector();
        _callDetector.Detected += source => _ = OnCallDetectedAsync(source);
        _callDetector.Ended += () => _ = OnCallEndedFromDetectorAsync();
        _callDetector.Start(_backgroundCts?.Token ?? CancellationToken.None);
    }

    private async Task OnCallDetectedAsync(CallSource source)
    {
        if (_practiceActive || _components.SessionManager.HasActiveSession)
            return;

        _autoDetectedSession = true;
        _tray.Notify("Call detected", $"Starting session ({source})…");

        if (!CheckLicenseOrNotify())
        {
            _autoDetectedSession = false;
            return;
        }

        var session = await _components.SessionManager.StartSessionAsync(source).ConfigureAwait(false);
        if (session is null)
        {
            _autoDetectedSession = false;
            return;
        }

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
            _autoDetectedSession = false;
            return;
        }

        await _components.Pipeline.StartAsync(_audioBridge.PipelineReader).ConfigureAwait(false);
    }

    private async Task OnCallEndedFromDetectorAsync()
    {
        if (!_autoDetectedSession || !_components.SessionManager.HasActiveSession)
            return;

        await EndSessionAsync().ConfigureAwait(false);
        _autoDetectedSession = false;
    }

    private async Task RunPracticeAsync(Dictionary<string, string> setup)
    {
        if (!CheckLicenseOrNotify() || _components.PracticeAgent is null)
            return;

        if (_practiceActive)
        {
            _tray.Notify("Practice", "A practice session is already running.");
            return;
        }

        var company = setup.GetValueOrDefault("company") ?? "the company";
        var role = setup.GetValueOrDefault("role") ?? "the role";
        var language = setup.GetValueOrDefault("language") ?? _components.Settings.UiLanguage;

        _tray.Notify("Practice", $"Researching {company}…");

        var setupDict = setup.ToDictionary(kv => kv.Key, kv => (object?)kv.Value);
        setupDict["language"] = language;
        setupDict["planned_time"] = setup.GetValueOrDefault("planned_time") ?? "30";

        var research = new Dictionary<string, object?>();
        if (_components.Researcher is not null)
        {
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
                research = (await _components.Researcher.ResearchAsync(company, role, language, cts.Token)
                    .ConfigureAwait(false)).ToDictionary(kv => kv.Key, kv => kv.Value);
            }
            catch
            {
            }
        }

        _tray.Notify("Practice", "Generating question plan…");
        IReadOnlyList<Dictionary<string, object?>> questionPlan;
        try
        {
            questionPlan = await _components.PracticeAgent.GenerateQuestionPlanAsync(setupDict, research)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _tray.Notify("Practice Failed", ex.Message);
            return;
        }

        if (questionPlan.Count == 0)
        {
            _tray.Notify("Practice", "No questions generated — please try again.");
            return;
        }

        var sessionName = $"{DateTime.Now:yyyy-MM-dd_HH-mm}_practice";
        var outputDir = Path.Combine(_components.Settings.SessionsDir, sessionName);
        _practiceSession = new PracticeSession(setupDict, research, questionPlan.ToList(), outputDir);
        _practiceFlow.Start(questionPlan.Count);
        _practiceActive = true;
        _practiceRecorder = new PracticeRecordingService(_components.Settings.SampleRate);

        _tray.Notify("Practice Ready", $"{questionPlan.Count} questions for {role} @ {company}");

        UiThread.Post(() =>
        {
            _practiceWindowVm = new PracticeWindowViewModel();
            _practiceWindowVm.RefreshStrings();
            WirePracticeWindow(_practiceWindowVm);
            _practiceWindow = new PracticeWindow { DataContext = _practiceWindowVm };
            _practiceWindow.Closed += (_, _) => _ = FinishPracticeSessionAsync();
            _practiceWindow.Show();

            var first = _practiceFlow.NextQuestion(_practiceSession);
            if (first is not null)
                ShowPracticeQuestion(first);
        });
    }

    private void WirePracticeWindow(PracticeWindowViewModel vm)
    {
        vm.RecordStarted += () =>
        {
            ClearPendingPracticeAudio();
            _practiceRecorder?.Start();
            vm.IsRecording = true;
            vm.CanSubmit = false;
            vm.TranscriptionText = "";
            vm.StatusText = Strings.T("practice_win_recording");
        };
        vm.RecordStopped += () => _ = HandlePracticeRecordingStoppedAsync();
        vm.SubmitRequested += () => _ = HandlePracticeSubmitAsync();
        vm.SkipRequested += () => _ = HandlePracticeSkipAsync();
        vm.EndSessionRequested += () => _ = FinishPracticeSessionAsync();
    }

    private void ClearPendingPracticeAudio()
    {
        if (string.IsNullOrWhiteSpace(_pendingPracticeAudioPath))
            return;

        try
        {
            if (File.Exists(_pendingPracticeAudioPath))
                File.Delete(_pendingPracticeAudioPath);
        }
        catch
        {
        }

        _pendingPracticeAudioPath = null;
        _pendingPracticeDuration = 0;
    }

    private Task HandlePracticeRecordingStoppedAsync()
    {
        if (_practiceWindowVm is null)
            return Task.CompletedTask;

        var (audioPath, duration) = _practiceRecorder?.Stop() ?? (string.Empty, 0);
        _practiceWindowVm.IsRecording = false;

        if (string.IsNullOrWhiteSpace(audioPath))
        {
            _practiceWindowVm.StatusText = Strings.T("practice_parse_failed");
            return Task.CompletedTask;
        }

        ClearPendingPracticeAudio();
        _pendingPracticeAudioPath = audioPath;
        _pendingPracticeDuration = duration;
        _practiceWindowVm.CanSubmit = true;
        _practiceWindowVm.StatusText = Strings.T("practice_win_recorded");
        return Task.CompletedTask;
    }

    private async Task HandlePracticeSubmitAsync()
    {
        if (_practiceSession is null || _practiceWindowVm is null || _currentPracticeQuestion is null)
            return;

        if (string.IsNullOrWhiteSpace(_pendingPracticeAudioPath))
            return;

        var audioPath = _pendingPracticeAudioPath;
        var duration = _pendingPracticeDuration;
        _pendingPracticeAudioPath = null;
        _pendingPracticeDuration = 0;

        _practiceWindowVm.CanSubmit = false;
        _practiceWindowVm.CanRecord = false;
        _practiceWindowVm.StatusText = Strings.T("practice_win_transcribing");

        var question = _currentPracticeQuestion.GetValueOrDefault("question")?.ToString() ?? "";
        var questionId = _currentPracticeQuestion.TryGetValue("id", out var idObj) &&
                         int.TryParse(idObj?.ToString(), out var qid)
            ? qid
            : 0;
        var questionType = _currentPracticeQuestion.GetValueOrDefault("type")?.ToString()
            ?? _currentPracticeQuestion.GetValueOrDefault("question_type")?.ToString()
            ?? "behavioral";

        var transcription = await Task.Run(() => WavTranscriptionHelper.TranscribeFile(
            audioPath, _components.TranscriptionEngine, _components.Settings.SampleRate)).ConfigureAwait(false);

        if (string.IsNullOrWhiteSpace(transcription))
            transcription = "[No speech detected]";

        UiThread.Post(() =>
        {
            _practiceWindowVm!.TranscriptionText = transcription;
            _practiceWindowVm.StatusText = Strings.T("practice_win_transcribed");
        });

        try
        {
            if (File.Exists(audioPath))
                File.Delete(audioPath);
        }
        catch
        {
        }

        if (_components.PracticeAgent is not null)
        {
            var evalTask = EvaluatePracticeAnswerAsync(question, questionId, questionType, transcription, duration);
            _practiceFlow.TrackEvalTask(evalTask);
        }

        await Task.Delay(1500).ConfigureAwait(false);
        var next = _practiceFlow.NextQuestion(_practiceSession);
        UiThread.Post(() =>
        {
            if (next is not null)
                ShowPracticeQuestion(next);
            else
                _practiceWindowVm!.StatusText = "All questions answered. End session to generate your report.";
        });
    }

    private void ShowPracticeQuestion(Dictionary<string, object?> question)
    {
        _currentPracticeQuestion = question;
        if (_practiceWindowVm is null)
            return;

        var (planned, followups) = _practiceFlow.TotalDisplay();
        _practiceWindowVm.SetQuestion(question, planned, followups);
        _practiceWindowVm.StatusText = Strings.T("practice_win_press_record");
    }

    private async Task EvaluatePracticeAnswerAsync(
        string question, int questionId, string questionType, string answer, double duration)
    {
        if (_practiceSession is null || _components.PracticeAgent is null)
            return;

        try
        {
            var evaluation = await _components.PracticeAgent.EvaluateAnswerAsync(
                question, questionType, answer, _practiceSession.Setup).ConfigureAwait(false);

            if (_practiceSession is null)
                return;

            var pair = _components.PracticeAgent.BuildQaPair(
                questionId, questionType, question, answer, evaluation, duration,
                evaluation.GetValueOrDefault("needs_follow_up") is true);
            _practiceSession.AddQaPair(pair);
            _practiceFlow.QueueFollowUp(evaluation, questionId);
        }
        catch
        {
            UiThread.Post(() => _practiceWindowVm!.StatusText = "Evaluation failed — check your LLM provider.");
        }
    }

    private Task HandlePracticeSkipAsync()
    {
        if (_practiceSession is null || _practiceWindowVm is null)
            return Task.CompletedTask;

        ClearPendingPracticeAudio();
        _practiceWindowVm.CanSubmit = false;

        var next = _practiceFlow.SkipQuestion(_practiceSession);
        UiThread.Post(() =>
        {
            if (next is not null)
                ShowPracticeQuestion(next);
            else
                _practiceWindowVm!.StatusText = "All planned questions covered.";
        });
        return Task.CompletedTask;
    }

    private async Task FinishPracticeSessionAsync()
    {
        if (_practiceFinishing)
            return;
        _practiceFinishing = true;

        if (!_practiceActive || _practiceSession is null || _components.PracticeAgent is null)
        {
            CleanupPractice();
            _practiceFinishing = false;
            return;
        }

        _tray.Notify("Practice", "Generating practice report…");
        await _practiceFlow.AwaitPendingEvalsAsync(TimeSpan.FromSeconds(30)).ConfigureAwait(false);
        PracticeFlowController.SortQaPairs(_practiceSession);

        Dictionary<string, object?> summary;
        Dictionary<string, object?> feedback;
        List<Dictionary<string, object?>> actions;
        try
        {
            (summary, feedback, actions) = await _components.PracticeAgent
                .GenerateSessionReportAsync(_practiceSession).ConfigureAwait(false);
        }
        catch
        {
            (summary, feedback, actions) = await _components.PracticeAgent
                .GenerateSessionReportAsync(_practiceSession).ConfigureAwait(false);
        }

        try
        {
            _practiceSession.SaveOutputs();
            if (!string.IsNullOrWhiteSpace(_practiceSession.OutputDir))
            {
                var metadata = new Dictionary<string, object?>
                {
                    ["source"] = "practice",
                    ["company"] = _practiceSession.Setup.GetValueOrDefault("company") ?? "",
                    ["role"] = _practiceSession.Setup.GetValueOrDefault("role") ?? "",
                    ["language"] = _practiceSession.Language,
                    ["name"] = $"Practice — {_practiceSession.Setup.GetValueOrDefault("role")}"
                };
                var writer = new SessionOutputWriter(_components.Settings);
                await writer.WriteAsync(
                    _practiceSession.OutputDir,
                    summary,
                    actions,
                    feedback,
                    metadata,
                    _practiceSession.ToTranscriptText()).ConfigureAwait(false);
                _reviewSessionDir = _practiceSession.OutputDir;
            }
        }
        catch
        {
        }

        _lastSummary = summary;
        _lastFeedback = feedback;
        _lastActions = actions.Cast<object>().ToList();
        var score = feedback.GetValueOrDefault("overall_score")?.ToString() ?? "?";

        CleanupPractice();
        UiThread.Post(() =>
        {
            RefreshReview();
            RefreshHistory();
            MainViewModel.NavigateTo("review");
        });
        _tray.Notify("Practice Complete", $"Score: {score}/10");
        _practiceFinishing = false;
    }

    private bool _practiceFinishing;

    private void CleanupPractice()
    {
        if (_practiceWindowVm?.IsRecording == true)
            _practiceRecorder?.Stop();
        ClearPendingPracticeAudio();
        _practiceFlow.Reset();
        _practiceSession = null;
        _practiceActive = false;
        _currentPracticeQuestion = null;
        _practiceRecorder?.Dispose();
        _practiceRecorder = null;

        UiThread.Post(() =>
        {
            if (_practiceWindow is not null)
            {
                _practiceWindow.Closed -= (_, _) => _ = FinishPracticeSessionAsync();
                _practiceWindow.Close();
                _practiceWindow = null;
            }
            _practiceWindowVm = null;
            _practiceFinishing = false;
        });
    }

    private void ShowCareerResult(string title, Dictionary<string, object?> payload)
    {
        var error = payload.TryGetValue("__error__", out var err) ? err?.ToString()?.Trim() : null;
        MainViewModel.Career.ResultText = !string.IsNullOrWhiteSpace(error)
            ? $"{title}\n\nError:\n  {error}"
            : FormatCareerResult(title, payload);
        MainViewModel.Career.SetLastResult(title, payload);
        MainViewModel.Career.StatusMessage = !string.IsNullOrWhiteSpace(error)
            ? error
            : Strings.T("career_done");
    }

    private static string FormatCareerResult(string title, Dictionary<string, object?> payload)
    {
        var lines = new List<string> { $"{title}\n" };
        if (payload.TryGetValue("rewritten_cv", out var rewritten) && !string.IsNullOrWhiteSpace(rewritten?.ToString()))
        {
            lines.Add("rewritten_cv:");
            lines.Add(rewritten.ToString()!);
            lines.Add("");
        }

        foreach (var (key, value) in payload)
        {
            if (key is "rewritten_cv" or "__error__")
                continue;

            lines.Add($"{key}:");
            AppendCareerValue(lines, value, "  ");
            lines.Add("");
        }

        return string.Join('\n', lines).TrimEnd();
    }

    private static void AppendCareerValue(List<string> lines, object? value, string indent)
    {
        switch (value)
        {
            case null:
                lines.Add($"{indent}(none)");
                break;
            case IEnumerable<object> list:
                if (!list.Any())
                {
                    lines.Add($"{indent}- (none)");
                    break;
                }

                foreach (var item in list)
                {
                    if (item is Dictionary<string, object?> dict)
                        lines.Add($"{indent}- {string.Join(" | ", dict.Select(kv => $"{kv.Key}: {kv.Value}"))}");
                    else
                        lines.Add($"{indent}- {item}");
                }
                break;
            case IEnumerable<KeyValuePair<string, object?>> dictPairs:
                foreach (var (k, v) in dictPairs)
                    lines.Add($"{indent}- {k}: {v}");
                break;
            default:
                lines.Add($"{indent}{value}");
                break;
        }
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

    private void RefreshLicenseStatus()
    {
        var vm = MainViewModel.Settings;
        if (DevMode.IsDevMode(_components.Settings) || BuildFlavor.IsNoLicenseBuild())
        {
            vm.LicenseStatus = "Dev / no-license build — checks skipped";
            return;
        }

        var state = LicenseGuard.GetRuntimeLicenseState();
        vm.LicenseStatus = state.TryGetValue("session_token", out var token) && !string.IsNullOrWhiteSpace(token)
            ? "Licensed — session active"
            : string.IsNullOrWhiteSpace(vm.LicenseKey)
                ? "No license key — activate to unlock coaching"
                : "License key saved — validate to activate";
    }

    private async Task ActivateLicenseAsync()
    {
        var vm = MainViewModel.Settings;
        if (string.IsNullOrWhiteSpace(vm.LicenseKey))
        {
            vm.StatusMessage = "Enter a license key first.";
            return;
        }

        vm.StatusMessage = "Validating license…";
        try
        {
            await _components.LicenseService.ValidateWithKeyAsync(vm.LicenseKey, persistKey: true)
                .ConfigureAwait(false);
            var secrets = new FileSecretStore(_components.Settings.DataDir);
            secrets.SetSecret("GOALSGUILD_LICENSE_KEY", vm.LicenseKey);
            RefreshLicenseStatus();
            vm.StatusMessage = "License activated.";
            _tray.Notify("License", vm.StatusMessage);
        }
        catch (Exception ex)
        {
            vm.StatusMessage = ex.Message;
            _tray.Notify("License failed", ex.Message);
        }
    }

    private async Task ActivateTrialAsync()
    {
        var vm = MainViewModel.Settings;
        if (string.IsNullOrWhiteSpace(vm.LicenseEmail) || string.IsNullOrWhiteSpace(vm.TrialToken))
        {
            vm.StatusMessage = "Enter trial email and activation token.";
            return;
        }

        vm.StatusMessage = "Activating trial…";
        try
        {
            var payload = await _components.LicenseService.ActivateTrialWithTokenAsync(
                vm.LicenseEmail,
                vm.TrialToken).ConfigureAwait(false);
            if (payload.TryGetValue("license_key", out var keyEl) && keyEl.ValueKind == JsonValueKind.String)
                vm.LicenseKey = keyEl.GetString() ?? "";
            RefreshLicenseStatus();
            vm.StatusMessage = "Trial activated.";
            _tray.Notify("Trial", vm.StatusMessage);
        }
        catch (Exception ex)
        {
            vm.StatusMessage = ex.Message;
            _tray.Notify("Trial failed", ex.Message);
        }
    }

    private async Task TestLlmAsync()
    {
        var vm = MainViewModel.Settings;
        vm.StatusMessage = "Testing LLM connection…";
        try
        {
            var ok = await _components.LlmClient.HealthCheckAsync().ConfigureAwait(false);
            vm.StatusMessage = ok ? "LLM connection OK." : "LLM health check failed.";
            _tray.Notify("LLM test", vm.StatusMessage);
        }
        catch (Exception ex)
        {
            vm.StatusMessage = ex.Message;
            _tray.Notify("LLM test failed", ex.Message);
        }
    }

    private async Task TestSttAsync()
    {
        var vm = MainViewModel.Settings;
        vm.StatusMessage = "Testing speech-to-text…";
        try
        {
            var loaded = await Task.Run(() => _components.TranscriptionEngine.Load()).ConfigureAwait(false);
            if (!loaded)
            {
                vm.StatusMessage = "STT engine could not load (check provider/model).";
                _tray.Notify("STT test", vm.StatusMessage);
                return;
            }

            var testAudio = DevTestAudio.ResolvePath();
            if (testAudio is not null)
            {
                var resultText = await Task.Run(() => WavTranscriptionHelper.TranscribeFile(
                    testAudio,
                    _components.TranscriptionEngine,
                    _components.Settings.SampleRate)).ConfigureAwait(false);
                vm.StatusMessage = string.IsNullOrWhiteSpace(resultText)
                    ? $"STT loaded but test audio returned no text ({Path.GetFileName(testAudio)})."
                    : $"STT OK — \"{Truncate(resultText, 80)}\"";
            }
            else
            {
                var silence = new float[_components.Settings.SampleRate];
                var result = await Task.Run(() =>
                    _components.TranscriptionEngine.Transcribe(silence, _components.Settings.SampleRate))
                    .ConfigureAwait(false);
                vm.StatusMessage = result.ErrorCode is null
                    ? $"STT engine OK ({_components.Settings.TranscriptionProvider})."
                    : $"STT returned error code {result.ErrorCode}.";
            }
            _tray.Notify("STT test", vm.StatusMessage);
        }
        catch (Exception ex)
        {
            vm.StatusMessage = ex.Message;
            _tray.Notify("STT test failed", ex.Message);
        }
    }

    private static string Truncate(string text, int max) =>
        text.Length <= max ? text : text[..max] + "…";

    private async Task ExportNotionAsync()
    {
        if (string.IsNullOrWhiteSpace(_reviewSessionDir))
        {
            _tray.Notify("Notion Export", "Open a session from History first.");
            return;
        }

        if (!_components.Settings.NotionEnabled)
        {
            _tray.Notify("Notion Export", "Set a Notion token in Settings.");
            MainViewModel.NavigateTo("settings");
            return;
        }

        try
        {
            var metadata = LoadSessionMetadata(_reviewSessionDir);
            var notion = new NotionWriter(_components.Settings.NotionToken);
            var result = await notion.ExportAsync(
                outputDir: _reviewSessionDir,
                summary: _lastSummary,
                actions: BuildActionDicts(),
                sessionMetadata: metadata,
                parentPageId: string.IsNullOrWhiteSpace(_components.Settings.NotionDefaultPageId)
                    ? null
                    : _components.Settings.NotionDefaultPageId,
                databaseId: string.IsNullOrWhiteSpace(_components.Settings.NotionDefaultDatabaseId)
                    ? null
                    : _components.Settings.NotionDefaultDatabaseId).ConfigureAwait(false);
            var msg = result.SummaryPage is not null
                ? $"Exported to Notion: {result.SummaryPage}"
                : "Notion export completed.";
            _tray.Notify("Notion Export", msg);
        }
        catch (Exception ex)
        {
            _tray.Notify("Notion Export failed", ex.Message);
        }
    }

    private async Task ReprocessSessionAsync()
    {
        if (string.IsNullOrWhiteSpace(_reviewSessionDir))
        {
            _tray.Notify("Reprocess", "Open a session from History first.");
            return;
        }

        var transcriptPath = Path.Combine(_reviewSessionDir, "transcript.txt");
        if (!File.Exists(transcriptPath))
        {
            _tray.Notify("Reprocess", "No transcript.txt found.");
            return;
        }

        var fullTranscript = await File.ReadAllTextAsync(transcriptPath).ConfigureAwait(false);
        if (fullTranscript.Trim().Length < 50)
        {
            _tray.Notify("Reprocess", "Transcript is too short to reprocess.");
            return;
        }

        if (MainViewModel.Review.InvertSpeakers)
        {
            const string placeholder = "\u200b_ME_\u200b";
            fullTranscript = fullTranscript
                .Replace("[Me]", placeholder, StringComparison.Ordinal)
                .Replace("[Other]", "[Me]", StringComparison.Ordinal)
                .Replace(placeholder, "[Other]", StringComparison.Ordinal);
        }

        var metadata = LoadSessionMetadata(_reviewSessionDir);
        var language = metadata.TryGetValue("language", out var lang) && lang is not null
            ? lang.ToString()!
            : _components.Settings.UiLanguage;

        _tray.Notify("Reprocess", "Regenerating summary…");
        try
        {
            await _components.Orchestrator.ReprocessTranscriptAsync(
                fullTranscript,
                language,
                metadata,
                _reviewSessionDir,
                _lastSummary,
                BuildActionDicts(),
                _lastFeedback).ConfigureAwait(false);
            var score = _lastFeedback.GetValueOrDefault("overall_score")?.ToString() ?? "?";
            _tray.Notify("Reprocess Complete", $"Score: {score}/10");
        }
        catch (Exception ex)
        {
            _tray.Notify("Reprocess failed", ex.Message);
        }
    }

    private async Task ExportIcalAsync()
    {
        if (string.IsNullOrWhiteSpace(_reviewSessionDir))
        {
            _tray.Notify("Calendar", "Open a session from History first.");
            return;
        }

        try
        {
            var metadata = LoadSessionMetadata(_reviewSessionDir);
            var writer = new ICalWriter();
            var path = await writer.WriteAsync(
                _reviewSessionDir,
                BuildActionDicts(),
                metadata,
                openInCalendar: true).ConfigureAwait(false);
            _tray.Notify("Calendar", path is not null ? $"Opened {path}" : "No calendar events created.");
        }
        catch (Exception ex)
        {
            _tray.Notify("Calendar failed", ex.Message);
        }
    }

    private List<Dictionary<string, object?>> BuildActionDicts()
    {
        var actions = new List<Dictionary<string, object?>>();
        foreach (var action in _lastActions)
        {
            if (action is Dictionary<string, object?> dict)
            {
                actions.Add(dict);
                continue;
            }

            if (action is IReadOnlyDictionary<string, object?> readOnly)
            {
                actions.Add(readOnly.ToDictionary(kv => kv.Key, kv => kv.Value));
                continue;
            }

            actions.Add(new Dictionary<string, object?> { ["title"] = action.ToString() ?? "" });
        }

        return actions;
    }

    private Dictionary<string, object?> LoadSessionMetadata(string sessionDir)
    {
        var manifestPath = Path.Combine(sessionDir, "manifest.json");
        if (!File.Exists(manifestPath))
            return new Dictionary<string, object?> { ["source"] = "meeting" };

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(manifestPath));
            if (doc.RootElement.TryGetProperty("metadata", out var meta) && meta.ValueKind == JsonValueKind.Object)
                return JsonElementToDict(meta);
        }
        catch
        {
        }

        return new Dictionary<string, object?> { ["source"] = "meeting" };
    }

    private async Task BrowseKnowledgeFileAsync()
    {
        var path = await DesktopShell.PickOpenFileAsync(
            _mainVisual,
            "Select document",
            "*.pdf", "*.txt", "*.md", "*.docx").ConfigureAwait(true);
        if (!string.IsNullOrWhiteSpace(path))
            MainViewModel.Knowledge.SelectedPath = path;
    }

    private async Task BrowseCareerCvFileAsync()
    {
        await LoadCvFileIntoCareerAsync().ConfigureAwait(true);
    }

    private async Task BrowsePracticeCvFileAsync()
    {
        var path = await DesktopShell.PickOpenFileAsync(
            _mainVisual,
            Strings.T("practice_select_cv"),
            "*.pdf", "*.txt", "*.md", "*.docx").ConfigureAwait(true);
        if (string.IsNullOrWhiteSpace(path))
            return;

        try
        {
            var text = await Task.Run(() => DocumentIngestor.ExtractText(path)).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(text))
            {
                UiThread.Post(() => MainViewModel.Practice.Status = Strings.T("practice_parse_failed"));
                return;
            }

            UiThread.Post(() => MainViewModel.Practice.SetCvFile(path, text));
        }
        catch (Exception ex)
        {
            UiThread.Post(() => MainViewModel.Practice.Status = Strings.T("practice_parse_failed"));
            _tray.Notify(Strings.T("practice_title"), ex.Message);
        }
    }

    private async Task LoadCvFileIntoCareerAsync()
    {
        var path = await DesktopShell.PickOpenFileAsync(
            _mainVisual,
            Strings.T("career_browse_cv"),
            "*.pdf", "*.txt", "*.md", "*.docx").ConfigureAwait(true);
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return;

        try
        {
            var text = await Task.Run(() => DocumentIngestor.ExtractText(path)).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(text))
            {
                UiThread.Post(() => MainViewModel.Career.StatusMessage = Strings.T("practice_parse_failed"));
                return;
            }

            UiThread.Post(() => MainViewModel.Career.SetCvFile(path, text));
        }
        catch (Exception ex)
        {
            UiThread.Post(() => MainViewModel.Career.StatusMessage = Strings.T("practice_parse_failed"));
            _tray.Notify(Strings.T("career_title"), ex.Message);
        }
    }

    private async Task ExportCareerResultAsync(string format)
    {
        var (title, payload) = MainViewModel.Career.GetLastResult();
        if (payload.Count == 0 || payload.ContainsKey("__error__"))
        {
            MainViewModel.Career.StatusMessage = Strings.T("career_nothing_to_export");
            return;
        }

        var ext = format switch
        {
            "pdf" => "pdf",
            "docx" => "docx",
            _ => "md"
        };
        var defaultName = $"career_{DateTime.Now:yyyyMMdd_HHmm}.{ext}";
        var path = await DesktopShell.PickSaveFileAsync(
            _mainVisual,
            Strings.T("career_export_title"),
            defaultName,
            $"*.{ext}").ConfigureAwait(true);
        if (string.IsNullOrWhiteSpace(path))
            return;

        try
        {
            switch (format)
            {
                case "pdf":
                    await CareerExporters.ExportPdfAsync(path, title, payload).ConfigureAwait(false);
                    break;
                case "docx":
                    await CareerExporters.ExportDocxAsync(path, title, payload).ConfigureAwait(false);
                    break;
                default:
                    await CareerExporters.ExportMarkdownAsync(path, title, payload).ConfigureAwait(false);
                    break;
            }

            MainViewModel.Career.StatusMessage = Strings.T("career_exported", Path.GetFileName(path));
            _tray.Notify(Strings.T("career_title"), MainViewModel.Career.StatusMessage);
        }
        catch (Exception ex)
        {
            MainViewModel.Career.StatusMessage = Strings.T("career_export_failed");
            _tray.Notify(Strings.T("career_title"), ex.Message);
        }
    }

    private async Task ActivateOnboardingLicenseAsync()
    {
        MainViewModel.Settings.LicenseEmail = OnboardingViewModel.LicenseEmail;
        MainViewModel.Settings.LicenseKey = OnboardingViewModel.LicenseKey;
        await ActivateLicenseAsync().ConfigureAwait(false);
        OnboardingViewModel.LicenseStatus = MainViewModel.Settings.StatusMessage;
    }

    private async Task ActivateOnboardingTrialAsync()
    {
        MainViewModel.Settings.LicenseEmail = OnboardingViewModel.LicenseEmail;
        MainViewModel.Settings.TrialToken = OnboardingViewModel.TrialToken;
        await ActivateTrialAsync().ConfigureAwait(false);
        OnboardingViewModel.LicenseStatus = MainViewModel.Settings.StatusMessage;
        OnboardingViewModel.LicenseKey = MainViewModel.Settings.LicenseKey;
    }

    private async Task RunOnboardingPrereqChecksAsync()
    {
        OnboardingViewModel.PrereqOllama = Strings.T("onboard_prereq_llm_checking");
        OnboardingViewModel.PrereqWhisper = Strings.T("onboard_prereq_stt_checking");
        OnboardingViewModel.PrereqAudio = OperatingSystem.IsWindows()
            ? Strings.T("onboard_prereq_audio_hint_win")
            : Strings.T("onboard_prereq_audio_hint_mac");

        try
        {
            var llmOk = await _components.LlmClient.HealthCheckAsync().ConfigureAwait(false);
            OnboardingViewModel.PrereqOllama = llmOk
                ? Strings.T("onboard_prereq_llm_ok")
                : Strings.T("onboard_prereq_llm_fail");
        }
        catch (Exception ex)
        {
            OnboardingViewModel.PrereqOllama = Strings.T("onboard_prereq_llm_err", ex.Message);
        }

        try
        {
            var loaded = await Task.Run(() => _components.TranscriptionEngine.Load()).ConfigureAwait(false);
            OnboardingViewModel.PrereqWhisper = loaded
                ? Strings.T("onboard_prereq_stt_ok")
                : Strings.T("onboard_prereq_stt_fail");
        }
        catch (Exception ex)
        {
            OnboardingViewModel.PrereqWhisper = Strings.T("onboard_prereq_stt_err", ex.Message);
        }

        OnboardingViewModel.PrereqsReady =
            OnboardingViewModel.PrereqOllama.StartsWith('✓') &&
            OnboardingViewModel.PrereqWhisper.StartsWith('✓');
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
        if (_callDetector is not null)
            await _callDetector.StopAsync();
        await _components.DisposeAsync();
    }
}
