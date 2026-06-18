using System.Globalization;
using Coach.Core.Utils;
using Microsoft.Extensions.Configuration;

namespace Coach.Core.Config;

public sealed class Settings
{
    public string LlmProvider { get; set; } = "ollama";
    public string LlmModel { get; set; } = "";

    public string OpenAiApiKey { get; set; } = "";
    public string AnthropicApiKey { get; set; } = "";
    public string GeminiApiKey { get; set; } = "";
    public string GroqApiKey { get; set; } = "";
    public string OpenRouterApiKey { get; set; } = "";
    public string OpenAiBaseUrl { get; set; } = "https://api.openai.com/v1";

    public string OllamaBaseUrl { get; set; } = "https://www.GoalsGuild.com";
    public string OllamaLlmModel { get; set; } = "mistral:7b-instruct";
    public string OllamaEmbedModel { get; set; } = "nomic-embed-text";
    public string RagEmbedProvider { get; set; } = "ollama";
    public string MlxEmbedModel { get; set; } = "mlx-community/all-MiniLM-L6-v2-4bit";
    public int MlxEmbedMaxLength { get; set; } = 512;
    public int MlxLmMaxTokens { get; set; } = 4096;

    public string AudioCaptureMode { get; set; } = "native";
    public string BlackholeDeviceName { get; set; } = SettingsPaths.DefaultSystemAudioDeviceName();
    public string AggregateDeviceName { get; set; } = "";
    public int BlackholeChannelCount { get; set; } = 2;
    public bool SpeakerSwap { get; set; }
    public int SampleRate { get; set; } = 16000;
    public int Channels { get; set; } = 1;

    public string TranscriptionProvider { get; set; } = "local";
    public string TranscriptionModel { get; set; } = "";
    public string DeepgramApiKey { get; set; } = "";
    public string WhisperModel { get; set; } = "large-v3-turbo-q4";
    public double TranscriptionSegmentDuration { get; set; } = 3.0;
    public double TranscriptionOverlapDuration { get; set; } = 0.5;
    public string LanguageHint { get; set; } = "auto";
    public string UiLanguage { get; set; } = "en";

    public int RagChunkSize { get; set; } = 512;
    public int RagChunkOverlap { get; set; } = 64;
    public int RagTopK { get; set; } = 5;
    public double SilenceThreshold { get; set; } = 0.005;

    public int SuggestionInterval { get; set; } = 20;
    public string OnlineEvalModel { get; set; } = "";
    public string PostcallEvalModel { get; set; } = "";

    public int EngagementWeeklyGoal { get; set; } = 3;
    public bool CallMonitoringEnabled { get; set; } = true;

    public string NotionToken { get; set; } = "";
    public string NotionDefaultPageId { get; set; } = "";
    public string NotionDefaultDatabaseId { get; set; } = "";

    public bool AppStoreEdition { get; set; }
    public string LicenseApiUrl { get; set; } = AppConstants.ProductionLicenseValidateUrl;
    public string LicenseApiCertSha256 { get; set; } = "";
    public string LicenseUpgradeUrl { get; set; } = AppConstants.ProductionLicenseUpgradeUrl;
    public bool GoalsGuildDevMode { get; set; }
    public string LicenseCacheSecret { get; set; } = "dev-cache-secret";
    public int LicenseHeartbeatIntervalSeconds { get; set; } = 300;

    public string DataDir { get; set; } = "";
    public string SessionsDir { get; set; } = "";
    public string KnowledgeBaseDir { get; set; } = "";
    public string ChromaDbDir { get; set; } = "";
    public string DocsDir { get; set; } = "";

    public bool NotionEnabled => !string.IsNullOrWhiteSpace(NotionToken);

    public void EnsureDirs()
    {
        foreach (var dir in new[] { DataDir, SessionsDir, KnowledgeBaseDir, ChromaDbDir, DocsDir })
        {
            if (!string.IsNullOrWhiteSpace(dir))
                Directory.CreateDirectory(dir);
        }
    }

    public void Normalize()
    {
        TranscriptionSegmentDuration = Math.Clamp(
            TranscriptionSegmentDuration <= 0 ? 3.0 : TranscriptionSegmentDuration, 1.0, 10.0);
        TranscriptionOverlapDuration = Math.Clamp(
            TranscriptionOverlapDuration < 0 ? 0.5 : TranscriptionOverlapDuration,
            0.0,
            Math.Max(0.0, TranscriptionSegmentDuration - 0.1));

        EngagementWeeklyGoal = Math.Clamp(EngagementWeeklyGoal <= 0 ? 3 : EngagementWeeklyGoal, 1, 14);

        LicenseApiUrl = AppConstants.ProductionLicenseValidateUrl;
        LicenseUpgradeUrl = AppConstants.ProductionLicenseUpgradeUrl;

        var appSupport = SettingsPaths.ComputeAppSupportDirectory();
        DataDir = ResolvePath(DataDir, appSupport);
        SessionsDir = ResolvePath(SessionsDir, Path.Combine(appSupport, "sessions"));
        KnowledgeBaseDir = ResolvePath(KnowledgeBaseDir, Path.Combine(appSupport, "knowledge_base"));
        ChromaDbDir = ResolvePath(ChromaDbDir, Path.Combine(appSupport, "chroma_db"));
        DocsDir = ResolvePath(DocsDir,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "GoalsGuild Coach"));

        if (AppStoreEdition)
            UseContainerPathsOnly(appSupport);
    }

    private void UseContainerPathsOnly(string appSupport)
    {
        DataDir = appSupport;
        SessionsDir = Path.Combine(appSupport, "sessions");
        KnowledgeBaseDir = Path.Combine(appSupport, "knowledge_base");
        ChromaDbDir = Path.Combine(appSupport, "chroma_db");
        DocsDir = Path.Combine(appSupport, "docs");
    }

    private static string ResolvePath(string value, string defaultValue)
    {
        if (string.IsNullOrWhiteSpace(value) || value == ".")
            return defaultValue;
        return value;
    }

    public static Settings Load(IConfiguration? configuration = null, string? repoRoot = null)
    {
        var appSupport = SettingsPaths.ComputeAppSupportDirectory();
        var envFile = SettingsPaths.ResolveEnvFilePath(appSupport, repoRoot);
        SettingsPaths.LoadDotEnvIntoEnvironment(envFile);

        var builder = new ConfigurationBuilder()
            .AddEnvironmentVariables();

        if (configuration is not null)
            builder.AddConfiguration(configuration);

        var config = builder.Build();
        var settings = new Settings();
        BindFromConfiguration(settings, config);

        settings.CallMonitoringEnabled = ParseBool(config["CALL_MONITORING_ENABLED"], settings.CallMonitoringEnabled);
        settings.GoalsGuildDevMode = ParseBool(config["GOALSGUILD_DEV_MODE"], settings.GoalsGuildDevMode);
        settings.AppStoreEdition = ParseAppStoreEdition(config["APP_STORE_EDITION"] ?? config["WINGMAN_APP_STORE"]);

        if (string.IsNullOrWhiteSpace(settings.BlackholeDeviceName))
            settings.BlackholeDeviceName = SettingsPaths.DefaultSystemAudioDeviceName();

        settings.Normalize();
        return settings;
    }

    public static void RefreshRuntimeSettings(Settings settings, string? repoRoot = null)
    {
        var fresh = Load(repoRoot: repoRoot);
        CopyFrom(fresh, settings);
    }

    public static void CopyFrom(Settings source, Settings target)
    {
        foreach (var property in typeof(Settings).GetProperties())
        {
            if (!property.CanWrite)
                continue;
            property.SetValue(target, property.GetValue(source));
        }
    }

    public static bool ParseBool(string? value, bool defaultValue = false)
    {
        if (string.IsNullOrWhiteSpace(value))
            return defaultValue;
        return value.Trim().ToLowerInvariant() is "1" or "true" or "yes";
    }

    private static bool ParseAppStoreEdition(string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
            return ParseBool(value);

        if (PlatformInfo.IsMacOS() && !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("APP_SANDBOX_CONTAINER_ID")))
            return true;

        return false;
    }

    public static void WriteEnvFile(IReadOnlyDictionary<string, string> overrides, string? envPath = null,
        IReadOnlySet<string>? secretKeys = null)
    {
        secretKeys ??= SecretEnvKeys;
        envPath ??= SettingsPaths.ResolveEnvFilePath(SettingsPaths.ComputeAppSupportDirectory());

        Directory.CreateDirectory(Path.GetDirectoryName(envPath)!);
        var lines = new List<string>();
        var updated = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (File.Exists(envPath))
        {
            foreach (var line in File.ReadAllLines(envPath))
            {
                var stripped = line.Trim();
                if (stripped.Length > 0 && !stripped.StartsWith('#') && stripped.Contains('='))
                {
                    var key = stripped.Split('=', 2)[0].Trim();
                    if (overrides.TryGetValue(key, out var val))
                    {
                        lines.Add(secretKeys.Contains(key) ? $"{key}=" : $"{key}={val}");
                        updated.Add(key);
                        continue;
                    }
                }

                lines.Add(line);
            }
        }

        foreach (var (key, val) in overrides)
        {
            if (!updated.Contains(key) && !secretKeys.Contains(key))
                lines.Add($"{key}={val}");
        }

        File.WriteAllText(envPath, string.Join(Environment.NewLine, lines) + Environment.NewLine);
    }

    private static void BindFromConfiguration(Settings settings, IConfiguration config)
    {
        settings.LlmProvider = config["LLM_PROVIDER"] ?? settings.LlmProvider;
        settings.LlmModel = config["LLM_MODEL"] ?? settings.LlmModel;
        settings.OpenAiApiKey = config["OPENAI_API_KEY"] ?? settings.OpenAiApiKey;
        settings.AnthropicApiKey = config["ANTHROPIC_API_KEY"] ?? settings.AnthropicApiKey;
        settings.GeminiApiKey = config["GEMINI_API_KEY"] ?? settings.GeminiApiKey;
        settings.GroqApiKey = config["GROQ_API_KEY"] ?? settings.GroqApiKey;
        settings.OpenRouterApiKey = config["OPENROUTER_API_KEY"] ?? settings.OpenRouterApiKey;
        settings.OpenAiBaseUrl = config["OPENAI_BASE_URL"] ?? settings.OpenAiBaseUrl;
        settings.OllamaBaseUrl = config["OLLAMA_BASE_URL"] ?? settings.OllamaBaseUrl;
        settings.OllamaLlmModel = config["OLLAMA_LLM_MODEL"] ?? settings.OllamaLlmModel;
        settings.OllamaEmbedModel = config["OLLAMA_EMBED_MODEL"] ?? settings.OllamaEmbedModel;
        settings.RagEmbedProvider = config["RAG_EMBED_PROVIDER"] ?? settings.RagEmbedProvider;
        settings.MlxEmbedModel = config["MLX_EMBED_MODEL"] ?? settings.MlxEmbedModel;
        settings.AudioCaptureMode = config["AUDIO_CAPTURE_MODE"] ?? settings.AudioCaptureMode;
        settings.BlackholeDeviceName = config["BLACKHOLE_DEVICE_NAME"] ?? settings.BlackholeDeviceName;
        settings.AggregateDeviceName = config["AGGREGATE_DEVICE_NAME"] ?? settings.AggregateDeviceName;
        settings.TranscriptionProvider = config["TRANSCRIPTION_PROVIDER"] ?? settings.TranscriptionProvider;
        settings.TranscriptionModel = config["TRANSCRIPTION_MODEL"] ?? settings.TranscriptionModel;
        settings.DeepgramApiKey = config["DEEPGRAM_API_KEY"] ?? settings.DeepgramApiKey;
        settings.WhisperModel = config["WHISPER_MODEL"] ?? settings.WhisperModel;
        settings.LanguageHint = config["LANGUAGE_HINT"] ?? settings.LanguageHint;
        settings.UiLanguage = config["UI_LANGUAGE"] ?? settings.UiLanguage;
        settings.NotionToken = config["NOTION_TOKEN"] ?? settings.NotionToken;
        settings.NotionDefaultPageId = config["NOTION_DEFAULT_PAGE_ID"] ?? settings.NotionDefaultPageId;
        settings.NotionDefaultDatabaseId = config["NOTION_DEFAULT_DATABASE_ID"] ?? settings.NotionDefaultDatabaseId;
        settings.LicenseApiCertSha256 = config["LICENSE_API_CERT_SHA256"] ?? settings.LicenseApiCertSha256;
        settings.LicenseCacheSecret = config["LICENSE_CACHE_SECRET"] ?? settings.LicenseCacheSecret;
        var dataDir = config["DATA_DIR"];
        settings.DataDir = string.IsNullOrWhiteSpace(dataDir) ? "" : dataDir;
        settings.SessionsDir = config["SESSIONS_DIR"] ?? settings.SessionsDir;
        settings.KnowledgeBaseDir = config["KNOWLEDGE_BASE_DIR"] ?? settings.KnowledgeBaseDir;
        settings.ChromaDbDir = config["CHROMA_DB_DIR"] ?? settings.ChromaDbDir;
        settings.DocsDir = config["DOCS_DIR"] ?? settings.DocsDir;
        settings.OnlineEvalModel = config["ONLINE_EVAL_MODEL"] ?? settings.OnlineEvalModel;
        settings.PostcallEvalModel = config["POSTCALL_EVAL_MODEL"] ?? settings.PostcallEvalModel;

        if (int.TryParse(config["MLX_EMBED_MAX_LENGTH"], out var mlxEmbedMax))
            settings.MlxEmbedMaxLength = mlxEmbedMax;
        if (int.TryParse(config["MLX_LM_MAX_TOKENS"], out var mlxLmMax))
            settings.MlxLmMaxTokens = mlxLmMax;
        if (int.TryParse(config["BLACKHOLE_CHANNEL_COUNT"], out var channelCount))
            settings.BlackholeChannelCount = channelCount;
        if (int.TryParse(config["SAMPLE_RATE"], out var sampleRate))
            settings.SampleRate = sampleRate;
        if (int.TryParse(config["CHANNELS"], out var channels))
            settings.Channels = channels;
        if (int.TryParse(config["RAG_CHUNK_SIZE"], out var ragChunk))
            settings.RagChunkSize = ragChunk;
        if (int.TryParse(config["RAG_CHUNK_OVERLAP"], out var ragOverlap))
            settings.RagChunkOverlap = ragOverlap;
        if (int.TryParse(config["RAG_TOP_K"], out var ragTopK))
            settings.RagTopK = ragTopK;
        if (int.TryParse(config["SUGGESTION_INTERVAL"], out var suggestionInterval))
            settings.SuggestionInterval = suggestionInterval;
        if (int.TryParse(config["ENGAGEMENT_WEEKLY_GOAL"], out var weeklyGoal))
            settings.EngagementWeeklyGoal = weeklyGoal;
        if (int.TryParse(config["LICENSE_HEARTBEAT_INTERVAL_SECONDS"], out var heartbeat))
            settings.LicenseHeartbeatIntervalSeconds = heartbeat;

        if (double.TryParse(config["TRANSCRIPTION_SEGMENT_DURATION"], NumberStyles.Float, CultureInfo.InvariantCulture, out var segmentDuration))
            settings.TranscriptionSegmentDuration = segmentDuration;
        if (double.TryParse(config["TRANSCRIPTION_OVERLAP_DURATION"], NumberStyles.Float, CultureInfo.InvariantCulture, out var overlapDuration))
            settings.TranscriptionOverlapDuration = overlapDuration;
        if (double.TryParse(config["SILENCE_THRESHOLD"], NumberStyles.Float, CultureInfo.InvariantCulture, out var silenceThreshold))
            settings.SilenceThreshold = silenceThreshold;

        settings.SpeakerSwap = ParseBool(config["SPEAKER_SWAP"], settings.SpeakerSwap);
    }

    public static readonly HashSet<string> SecretEnvKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "OPENAI_API_KEY",
        "ANTHROPIC_API_KEY",
        "GEMINI_API_KEY",
        "GROQ_API_KEY",
        "OPENROUTER_API_KEY",
        "DEEPGRAM_API_KEY",
        "NOTION_TOKEN",
        "GOALSGUILD_LICENSE_KEY",
        "GOALSGUILD_LICENSE_SESSION_TOKEN",
        "GOALSGUILD_LICENSE_CACHE_BLOB"
    };
}

public static class SettingsProvider
{
    private static Settings? _instance;
    private static readonly object Gate = new();

    public static Settings GetSettings(string? repoRoot = null)
    {
        if (_instance is not null)
            return _instance;

        lock (Gate)
        {
            _instance ??= Settings.Load(repoRoot: repoRoot);
            return _instance;
        }
    }

    public static void ResetForTests()
    {
        lock (Gate)
            _instance = null;
    }

    public static string AppSupportDir => SettingsPaths.ComputeAppSupportDirectory();

    public static string OldAppSupportDir =>
        SettingsPaths.ComputeOldAppSupportDirectory(AppSupportDir);
}
