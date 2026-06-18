namespace Coach.Transcription;

public static class TranscriptionProviderDefaults
{
    public static readonly IReadOnlyDictionary<string, string> Models = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["local"] = "base",
        ["openai"] = "whisper-1",
        ["groq"] = "whisper-large-v3-turbo",
        ["deepgram"] = "nova-2"
    };
}

public sealed class TranscriptionSettings
{
    public string TranscriptionProvider { get; set; } = "local";
    public string TranscriptionModel { get; set; } = "";
    public string LanguageHint { get; set; } = "auto";
    public string OpenAiApiKey { get; set; } = "";
    public string GroqApiKey { get; set; } = "";
    public string DeepgramApiKey { get; set; } = "";
    public string OpenAiBaseUrl { get; set; } = "https://api.openai.com/v1";
    public string WhisperModel { get; set; } = "base";
    public string ModelDirectory { get; set; } = "";
}
