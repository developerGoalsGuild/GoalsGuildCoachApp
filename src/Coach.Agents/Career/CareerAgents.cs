using Coach.Agents.Llm;
using Coach.Agents.Prompts;
using Coach.Core.Config;
using Coach.Rag.Retrieval;

namespace Coach.Agents.Career;

public sealed class CvAgent : BaseAgent
{
    public CvAgent(Settings settings, ILlmClient llmClient, RagRetriever? retriever = null)
        : base(settings, llmClient, retriever)
    {
    }

    public override async Task<IReadOnlyDictionary<string, object?>> RunAsync(IReadOnlyDictionary<string, object?> context, CancellationToken cancellationToken = default)
    {
        var cv = context.GetValueOrDefault("cv_text")?.ToString()?.Trim() ?? string.Empty;
        var jd = context.GetValueOrDefault("job_description")?.ToString()?.Trim() ?? string.Empty;
        if (cv.Length == 0 || jd.Length == 0)
            return EmptyCv();

        var language = DetectLanguage(context);
        var role = context.GetValueOrDefault("target_role")?.ToString() ?? string.Empty;
        var rag = context.GetValueOrDefault("rag_context")?.ToString()
                  ?? await GetRagContextAsync($"{role} {jd[..Math.Min(jd.Length, 350)]}", 4, cancellationToken).ConfigureAwait(false);

        var prompt = $"CV:\n{cv[..Math.Min(cv.Length, 8000)]}\n\nJob:\n{jd[..Math.Min(jd.Length, 8000)]}\n\nRole: {role}\nContext:\n{rag}";
        try
        {
            using var doc = await LlmClient.ParseJsonResponseAsync(prompt, AgentPrompts.CvReshapeSystem(language), ResolveModelOverride("postcall_eval_model"), 0.3, cancellationToken)
                .ConfigureAwait(false);
            var merged = EmptyCv();
            foreach (var kv in JsonToDictionary(doc))
                merged[kv.Key] = kv.Value;
            if (string.IsNullOrWhiteSpace(merged.GetValueOrDefault("rewritten_cv")?.ToString()))
                merged["__error__"] = "CV reshape failed: model did not return rewritten_cv.";
            return merged;
        }
        catch (Exception ex)
        {
            return new Dictionary<string, object?> { ["__error__"] = $"CV reshape failed: {ex.Message}" };
        }
    }

    private static Dictionary<string, object?> EmptyCv() => new()
    {
        ["title"] = "ATS-Optimized Resume",
        ["rewritten_cv"] = string.Empty,
        ["sections"] = new List<object>(),
        ["ats_score"] = 0,
        ["changes_made"] = new List<object>(),
        ["keywords_covered"] = new List<object>(),
        ["missing_keywords"] = new List<object>(),
    };
}

public sealed class CoverLetterAgent : BaseAgent
{
    public CoverLetterAgent(Settings settings, ILlmClient llmClient, RagRetriever? retriever = null)
        : base(settings, llmClient, retriever)
    {
    }

    public override async Task<IReadOnlyDictionary<string, object?>> RunAsync(IReadOnlyDictionary<string, object?> context, CancellationToken cancellationToken = default)
    {
        var cv = context.GetValueOrDefault("cv_text")?.ToString()?.Trim() ?? string.Empty;
        var jd = context.GetValueOrDefault("job_description")?.ToString()?.Trim() ?? string.Empty;
        if (cv.Length == 0 || jd.Length == 0)
            return EmptyCoverLetter();

        var language = DetectLanguage(context);
        var company = context.GetValueOrDefault("company_name")?.ToString() ?? string.Empty;
        var tone = context.GetValueOrDefault("tone")?.ToString()?.Trim();
        if (string.IsNullOrWhiteSpace(tone))
            tone = "professional";
        var prompt = $"Company: {company}\nTone: {tone}\nCV:\n{cv[..Math.Min(cv.Length, 6000)]}\n\nJob:\n{jd[..Math.Min(jd.Length, 6000)]}";

        try
        {
            using var doc = await LlmClient.ParseJsonResponseAsync(prompt, AgentPrompts.CoverLetterSystem(language), ResolveModelOverride("postcall_eval_model"), 0.45, cancellationToken)
                .ConfigureAwait(false);
            var merged = EmptyCoverLetter();
            foreach (var kv in JsonToDictionary(doc))
                merged[kv.Key] = kv.Value;
            if (string.IsNullOrWhiteSpace(merged.GetValueOrDefault("cover_letter")?.ToString()))
                merged["__error__"] = "Cover letter failed: empty response.";
            return merged;
        }
        catch (Exception ex)
        {
            return new Dictionary<string, object?> { ["__error__"] = $"Cover letter failed: {ex.Message}" };
        }
    }

    private static Dictionary<string, object?> EmptyCoverLetter() => new()
    {
        ["cover_letter"] = string.Empty,
        ["key_matches"] = new List<object>(),
        ["tone"] = "professional",
    };
}

public sealed class MatchAgent : BaseAgent
{
    public MatchAgent(Settings settings, ILlmClient llmClient, RagRetriever? retriever = null)
        : base(settings, llmClient, retriever)
    {
    }

    public override async Task<IReadOnlyDictionary<string, object?>> RunAsync(IReadOnlyDictionary<string, object?> context, CancellationToken cancellationToken = default)
    {
        var cv = context.GetValueOrDefault("cv_text")?.ToString()?.Trim() ?? string.Empty;
        var jd = context.GetValueOrDefault("job_description")?.ToString()?.Trim() ?? string.Empty;
        if (cv.Length == 0 || jd.Length == 0)
            return EmptyMatch();

        var language = DetectLanguage(context);
        var prompt = $"CV:\n{cv[..Math.Min(cv.Length, 8000)]}\n\nJob:\n{jd[..Math.Min(jd.Length, 8000)]}";
        try
        {
            using var doc = await LlmClient.ParseJsonResponseAsync(prompt, AgentPrompts.JdMatchSystem(language), ResolveModelOverride("postcall_eval_model"), 0.2, cancellationToken)
                .ConfigureAwait(false);
            var merged = EmptyMatch();
            foreach (var kv in JsonToDictionary(doc))
                merged[kv.Key] = kv.Value;
            return merged;
        }
        catch (Exception ex)
        {
            return new Dictionary<string, object?> { ["__error__"] = $"JD match failed: {ex.Message}" };
        }
    }

    private static Dictionary<string, object?> EmptyMatch() => new()
    {
        ["overall_score"] = 0,
        ["keyword_matches"] = new List<object>(),
        ["missing_keywords"] = new List<object>(),
        ["section_scores"] = new Dictionary<string, object?> { ["skills"] = 0, ["experience"] = 0, ["education"] = 0 },
        ["gap_analysis"] = new List<object>(),
        ["strengths"] = new List<object>(),
    };
}

public sealed class KeywordAgent : BaseAgent
{
    public KeywordAgent(Settings settings, ILlmClient llmClient, RagRetriever? retriever = null)
        : base(settings, llmClient, retriever)
    {
    }

    public override async Task<IReadOnlyDictionary<string, object?>> RunAsync(IReadOnlyDictionary<string, object?> context, CancellationToken cancellationToken = default)
    {
        var cv = context.GetValueOrDefault("cv_text")?.ToString()?.Trim() ?? string.Empty;
        var jd = context.GetValueOrDefault("job_description")?.ToString()?.Trim() ?? string.Empty;
        if (cv.Length == 0 || jd.Length == 0)
            return EmptyKeywords();

        var language = DetectLanguage(context);
        var prompt = $"CV:\n{cv[..Math.Min(cv.Length, 8000)]}\n\nJob:\n{jd[..Math.Min(jd.Length, 8000)]}";
        try
        {
            using var doc = await LlmClient.ParseJsonResponseAsync(prompt, AgentPrompts.KeywordOptimizerSystem(language), ResolveModelOverride("postcall_eval_model"), 0.2, cancellationToken)
                .ConfigureAwait(false);
            var merged = EmptyKeywords();
            foreach (var kv in JsonToDictionary(doc))
                merged[kv.Key] = kv.Value;
            return merged;
        }
        catch (Exception ex)
        {
            return new Dictionary<string, object?> { ["__error__"] = $"Keyword optimization failed: {ex.Message}" };
        }
    }

    private static Dictionary<string, object?> EmptyKeywords() => new()
    {
        ["extracted_keywords"] = new List<object>(),
        ["insertion_suggestions"] = new List<object>(),
        ["density_score"] = 0,
    };
}

public sealed class LinkedInAgent : BaseAgent
{
    public LinkedInAgent(Settings settings, ILlmClient llmClient, RagRetriever? retriever = null)
        : base(settings, llmClient, retriever)
    {
    }

    public override async Task<IReadOnlyDictionary<string, object?>> RunAsync(IReadOnlyDictionary<string, object?> context, CancellationToken cancellationToken = default)
    {
        var profile = context.GetValueOrDefault("current_profile")?.ToString()?.Trim() ?? string.Empty;
        var role = context.GetValueOrDefault("target_role")?.ToString()?.Trim() ?? string.Empty;
        if (profile.Length == 0 || role.Length == 0)
            return EmptyLinkedIn();

        var language = DetectLanguage(context);
        var jd = context.GetValueOrDefault("job_description")?.ToString() ?? string.Empty;
        var rag = context.GetValueOrDefault("rag_context")?.ToString()
                  ?? await GetRagContextAsync($"{role} {jd[..Math.Min(jd.Length, 260)]}", 3, cancellationToken).ConfigureAwait(false);
        var prompt = $"Role: {role}\nProfile:\n{profile}\n\nJob:\n{jd}\n\nContext:\n{rag}";

        try
        {
            using var doc = await LlmClient.ParseJsonResponseAsync(prompt, AgentPrompts.LinkedInOptimizerSystem(language), ResolveModelOverride("postcall_eval_model"), 0.35, cancellationToken)
                .ConfigureAwait(false);
            var merged = EmptyLinkedIn();
            foreach (var kv in JsonToDictionary(doc))
                merged[kv.Key] = kv.Value;
            return merged;
        }
        catch (Exception ex)
        {
            return new Dictionary<string, object?> { ["__error__"] = $"LinkedIn optimization failed: {ex.Message}" };
        }
    }

    private static Dictionary<string, object?> EmptyLinkedIn() => new()
    {
        ["headline"] = string.Empty,
        ["summary"] = string.Empty,
        ["experience_bullets"] = new List<object>(),
        ["skills_to_add"] = new List<object>(),
    };
}
