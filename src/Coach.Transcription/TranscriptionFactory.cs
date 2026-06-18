namespace Coach.Transcription;

public static class TranscriptionFactory
{
    public static ITranscriptionEngine Create(TranscriptionSettings settings)
    {
        var provider = (settings.TranscriptionProvider ?? "local").Trim().ToLowerInvariant();
        var customModel = settings.TranscriptionModel?.Trim() ?? "";
        var model = string.IsNullOrWhiteSpace(customModel)
            ? TranscriptionProviderDefaults.Models.GetValueOrDefault(provider, "")
            : customModel;
        var language = string.IsNullOrWhiteSpace(settings.LanguageHint) ? "auto" : settings.LanguageHint;

        return provider switch
        {
            "local" => new WhisperNetEngine(
                string.IsNullOrWhiteSpace(customModel) ? settings.WhisperModel : customModel,
                language,
                ResolveModelDirectory(settings)),
            "openai" => new CloudWhisperEngine(
                settings.OpenAiApiKey,
                model,
                language,
                settings.OpenAiBaseUrl),
            "groq" => new GroqWhisperEngine(settings.GroqApiKey, model, language),
            "deepgram" => new DeepgramEngine(settings.DeepgramApiKey, model, language),
            _ => new WhisperNetEngine(
                string.IsNullOrWhiteSpace(customModel) ? settings.WhisperModel : customModel,
                language,
                ResolveModelDirectory(settings))
        };
    }

    private static string ResolveModelDirectory(TranscriptionSettings settings)
    {
        if (!string.IsNullOrWhiteSpace(settings.ModelDirectory))
            return settings.ModelDirectory;

        return Path.Combine(Path.GetTempPath(), "GoalsGuildCoach", "models");
    }
}
