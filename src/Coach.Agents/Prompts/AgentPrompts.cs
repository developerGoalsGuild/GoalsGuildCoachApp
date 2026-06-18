using System.Reflection;
using System.Text;
using System.Text.Json;
using Coach.Licensing;

namespace Coach.Agents.Prompts;

public static class SystemPromptLoader
{
    private static readonly Assembly Assembly = typeof(SystemPromptLoader).Assembly;
    private static readonly Dictionary<string, string> Cache = new(StringComparer.Ordinal);
    private static Dictionary<string, string>? _licensedCache;
    private static bool _licensedCacheLoaded;

    public static void InvalidateLicensedCache()
    {
        _licensedCache = null;
        _licensedCacheLoaded = false;
        Cache.Clear();
    }

    public static string Load(string fileName)
    {
        EnsureLicensedCache();
        if (_licensedCache?.TryGetValue(fileName, out var licensed) == true)
            return licensed;

        if (Cache.TryGetValue(fileName, out var cached))
            return cached;

        var resourceName = Assembly.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith(fileName, StringComparison.OrdinalIgnoreCase));
        if (resourceName is null)
            throw new FileNotFoundException($"Embedded prompt not found: {fileName}");

        using var stream = Assembly.GetManifestResourceStream(resourceName)
            ?? throw new FileNotFoundException($"Embedded prompt stream missing: {fileName}");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var text = reader.ReadToEnd().Trim();
        Cache[fileName] = text;
        return text;
    }

    private static void EnsureLicensedCache()
    {
        if (_licensedCacheLoaded)
            return;

        _licensedCacheLoaded = true;
        _licensedCache = new Dictionary<string, string>(StringComparer.Ordinal);
        var state = LicenseGuard.GetRuntimeLicenseState();
        if (!state.TryGetValue("session_token", out var token) || string.IsNullOrWhiteSpace(token))
            return;
        if (!state.TryGetValue("prompt_bundle", out var bundle) || string.IsNullOrWhiteSpace(bundle))
            return;

        try
        {
            var key = PromptCrypto.ExtractPromptKeyFromJwt(token);
            var decrypted = PromptCrypto.DecryptPromptBundle(bundle, key);
            if (decrypted.TryGetValue("prompts", out var promptsEl) && promptsEl.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in promptsEl.EnumerateObject())
                {
                    var value = prop.Value.ValueKind == JsonValueKind.String
                        ? prop.Value.GetString()?.Trim() ?? ""
                        : prop.Value.ToString();
                    if (!string.IsNullOrWhiteSpace(value))
                        _licensedCache[prop.Name] = value;
                }
            }
        }
        catch
        {
            _licensedCache.Clear();
        }
    }

    public static string ForLanguage(string baseName, string language)
    {
        language = NormalizeLanguage(language);
        if (language is "es" or "fr")
        {
            var suffix = Load(language switch
            {
                "es" => "suffix_es.txt",
                _ => "suffix_fr.txt",
            });
            return Load($"{baseName}_en.txt") + "\n\n" + suffix;
        }

        var localized = $"{baseName}_{language}.txt";
        try
        {
            return Load(localized);
        }
        catch (FileNotFoundException)
        {
            return Load($"{baseName}_en.txt");
        }
    }

    public static string NormalizeLanguage(string? language) =>
        language switch
        {
            "pt" or "es" or "fr" => language,
            _ => "en",
        };
}

public static class AgentPrompts
{
    public static string SuggestionSystem(string language) => SystemPromptLoader.ForLanguage("suggestion_system", language);
    public static string SummarySystem(string language) => SystemPromptLoader.ForLanguage("summary_system", language);
    public static string ActionSystem(string language) => SystemPromptLoader.ForLanguage("action_system", language);
    public static string FeedbackSystem(string language) => SystemPromptLoader.ForLanguage("feedback_system", language);
    public static string CvReshapeSystem(string language) => SystemPromptLoader.ForLanguage("cv_reshape_system", language);
    public static string CoverLetterSystem(string language) => SystemPromptLoader.ForLanguage("cover_letter_system", language);
    public static string JdMatchSystem(string language) => SystemPromptLoader.ForLanguage("jd_match_system", language);
    public static string KeywordOptimizerSystem(string language) => SystemPromptLoader.ForLanguage("keyword_optimizer_system", language);
    public static string LinkedInOptimizerSystem(string language) => SystemPromptLoader.ForLanguage("linkedin_optimizer_system", language);
    public static string PracticePlanSystem(string language) => SystemPromptLoader.ForLanguage("practice_plan_system", language);
    public static string PracticeEvaluateSystem(string language) => SystemPromptLoader.ForLanguage("practice_evaluate_system", language);
    public static string PracticeReportSystem(string language) => SystemPromptLoader.ForLanguage("practice_report_system", language);

    public static string SuggestionUser(string recentTranscript, string ragContext, string language, string lastQuestion)
    {
        var questionBlock = string.IsNullOrWhiteSpace(lastQuestion)
            ? string.Empty
            : $"\nLast question:\n---\n{lastQuestion.Trim()}\n---\n";

        return $"""
            [Me] = candidate | [Other] = interviewer
            {questionBlock}
            Recent conversation:
            ---
            {recentTranscript}
            ---

            Context:
            ---
            {(string.IsNullOrWhiteSpace(ragContext) ? "No documents loaded." : ragContext)}
            ---
            """;
    }

    public static string SummaryUser(string fullTranscript, string ragContext, IReadOnlyDictionary<string, object> metadata, string language)
    {
        var snippet = fullTranscript.Length > 8000 ? fullTranscript[^8000..] : fullTranscript;
        return $"""
            Metadata: duration={metadata.GetValueOrDefault("duration_minutes")} source={metadata.GetValueOrDefault("source")}
            Transcript:
            ---
            {snippet}
            ---
            Context:
            ---
            {(string.IsNullOrWhiteSpace(ragContext) ? "No documents loaded." : ragContext)}
            ---
            """;
    }

    public static string ActionUser(IReadOnlyDictionary<string, object?> summary, string fullTranscript, string ragContext, string language)
    {
        var summaryText = summary.GetValueOrDefault("executive_summary")?.ToString() ?? string.Empty;
        var transcript = fullTranscript.Length > 4500 ? fullTranscript[^4500..] : fullTranscript;
        return $"""
            Summary: {summaryText}
            Transcript:
            ---
            {transcript}
            ---
            Context:
            ---
            {(string.IsNullOrWhiteSpace(ragContext) ? "No documents loaded." : ragContext)}
            ---
            """;
    }

    public static string FeedbackUser(IReadOnlyDictionary<string, object?> summary, IReadOnlyList<object> actions, string fullTranscript, string ragContext, string language)
    {
        var transcript = fullTranscript.Length > 4500 ? fullTranscript[^4500..] : fullTranscript;
        return $"""
            Summary: {summary.GetValueOrDefault("executive_summary")}
            Assessment: {summary.GetValueOrDefault("hr_assessment")}
            Actions count: {actions.Count}
            Transcript:
            ---
            {transcript}
            ---
            Context:
            ---
            {(string.IsNullOrWhiteSpace(ragContext) ? "No documents loaded." : ragContext)}
            ---
            """;
    }
}
