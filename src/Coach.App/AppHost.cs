using Coach.Agents;
using Coach.Agents.Career;
using Coach.Agents.Llm;
using Coach.Agents.Practice;
using Coach.Audio;
using Coach.Core.Config;
using Coach.Core.Core;
using Coach.Licensing;
using Coach.Rag.Chunking;
using Coach.Rag.Embedding;
using Coach.Rag.Ingestion;
using Coach.Rag.Retrieval;
using Coach.Rag.Storage;
using Coach.Rag.Watching;
using Coach.Transcription;
using Microsoft.Extensions.Logging;

namespace Coach.App;

public static class AppHost
{
    public static AppComponents BuildComponents(
        Settings settings,
        ILoggerFactory? loggerFactory = null,
        Func<AudioCaptureSettings, CaptureSelection>? captureFactory = null)
    {
        loggerFactory ??= LoggerFactory.Create(builder => builder.AddConsole());
        settings.EnsureDirs();

        var eventBus = new EventBus(loggerFactory.CreateLogger<EventBus>());
        eventBus.Start();

        var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(120) };
        var llm = LlmClientFactory.Create(settings, httpClient);

        var chunker = new SmartChunker(settings.RagChunkSize, settings.RagChunkOverlap);
        var embedder = EmbedderFactory.Create(settings, httpClient, eventBus);
        var storePath = Path.Combine(settings.ChromaDbDir, "vectors.db");
        var store = new SqliteVectorStore(storePath);
        store.Initialize();
        var ingestor = new DocumentIngestor(chunker, embedder, store, eventBus);
        var retriever = new RagRetriever(embedder, store);

        DocsWatcher? docsWatcher = settings.AppStoreEdition
            ? null
            : new DocsWatcher(settings.DocsDir, ingestor);

        var suggestionAgent = new SuggestionAgent(settings, llm, retriever);
        var summaryAgent = new SummaryAgent(settings, llm, retriever);
        var actionAgent = new ActionAgent(settings, llm, retriever);
        var feedbackAgent = new FeedbackAgent(settings, llm, retriever);
        var orchestrator = new AgentOrchestrator(
            eventBus,
            settings,
            suggestionAgent,
            summaryAgent,
            actionAgent,
            feedbackAgent);
        orchestrator.Start();
        Coach.Agents.Prompts.SystemPromptLoader.InvalidateLicensedCache();
        LicenseGuard.RuntimeStateChanged += () =>
            Coach.Agents.Prompts.SystemPromptLoader.InvalidateLicensedCache();

        var captureSettings = new AudioCaptureSettings
        {
            AudioCaptureMode = ParseCaptureMode(settings.AudioCaptureMode),
            SampleRate = settings.SampleRate,
            AggregateDeviceName = settings.AggregateDeviceName,
            BlackholeDeviceName = settings.BlackholeDeviceName,
            AppStoreEdition = settings.AppStoreEdition
        };
        captureFactory ??= settings => AudioCaptureFactory.Create(settings);
        var captureSelection = captureFactory(captureSettings);

        var transcriptionSettings = new TranscriptionSettings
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
        Directory.CreateDirectory(transcriptionSettings.ModelDirectory);
        var engine = TranscriptionFactory.Create(transcriptionSettings);
        var pipeline = new TranscriptionPipeline(
            eventBus,
            engine,
            settings.SampleRate,
            captureSelection.ChannelCount,
            settings.SpeakerSwap,
            settings.SilenceThreshold,
            captureSelection.MicOnlyMode,
            settings.TranscriptionSegmentDuration,
            settings.TranscriptionOverlapDuration);

        var licenseService = LicenseService.Create(settings, httpClient);
        var sessionManager = new SessionManager(
            eventBus,
            settings,
            new LicenseGuardAdapter(settings),
            loggerFactory.CreateLogger<SessionManager>());

        var practiceAgent = new InterviewAgent(settings, llm, retriever);
        var researcher = new DuckDuckGoResearchService(new HttpClient(), llm);

        return new AppComponents
        {
            Settings = settings,
            EventBus = eventBus,
            SessionManager = sessionManager,
            CaptureSelection = captureSelection,
            Pipeline = pipeline,
            TranscriptionEngine = engine,
            Orchestrator = orchestrator,
            LicenseService = licenseService,
            Ingestor = ingestor,
            Retriever = retriever,
            LlmClient = llm,
            DocsWatcher = docsWatcher,
            PracticeAgent = practiceAgent,
            Researcher = researcher,
            CvAgent = new CvAgent(settings, llm, retriever),
            CoverLetterAgent = new CoverLetterAgent(settings, llm, retriever),
            MatchAgent = new MatchAgent(settings, llm, retriever),
            KeywordAgent = new KeywordAgent(settings, llm, retriever),
            LinkedInAgent = new LinkedInAgent(settings, llm, retriever)
        };
    }

    private static AudioCaptureMode ParseCaptureMode(string? mode) =>
        (mode ?? "native").Trim().ToLowerInvariant() switch
        {
            "virtual" => AudioCaptureMode.Virtual,
            "mic_only" or "mic-only" or "mic" => AudioCaptureMode.MicOnly,
            "auto" => AudioCaptureMode.Auto,
            _ => AudioCaptureMode.Native
        };

    private sealed class LicenseGuardAdapter(Settings settings) : ILicenseGuard
    {
        public void AssertLicensed() => LicenseGuard.AssertLicensed(settings);
    }
}
