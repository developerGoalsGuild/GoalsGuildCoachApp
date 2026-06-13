using System.Text.Json;
using Coach.Agents.Llm;
using Coach.Agents.Prompts;
using Coach.Core.Config;
using Coach.Rag.Retrieval;

namespace Coach.Agents;

public sealed class SuggestionAgent : BaseAgent
{
    private static readonly Dictionary<string, object?> Empty = new() { ["suggestions"] = new List<object>(), ["quick_topics"] = new List<object>() };

    public SuggestionAgent(Settings settings, ILlmClient llmClient, RagRetriever? retriever = null)
        : base(settings, llmClient, retriever)
    {
    }

    public override async Task<IReadOnlyDictionary<string, object?>> RunAsync(IReadOnlyDictionary<string, object?> context, CancellationToken cancellationToken = default)
    {
        var language = DetectLanguage(context);
        var recent = context.GetValueOrDefault("recent_transcript")?.ToString()?.Trim() ?? string.Empty;
        var lastQuestion = context.GetValueOrDefault("last_question")?.ToString()?.Trim() ?? string.Empty;
        if (recent.Length < 50)
            return lastQuestion.Length > 0 ? SuggestionFallback.Build(lastQuestion, language) : Empty;

        var rag = await GetRagContextAsync(recent[..Math.Min(recent.Length, 500)], cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var userPrompt = AgentPrompts.SuggestionUser(recent, rag, language, lastQuestion);

        try
        {
            using var doc = await LlmClient.ParseJsonResponseAsync(
                userPrompt,
                AgentPrompts.SuggestionSystem(language),
                ResolveModelOverride("online_eval_model"),
                0.35,
                cancellationToken).ConfigureAwait(false);
            return SuggestionNormalizer.Normalize(doc, lastQuestion, language);
        }
        catch
        {
            return SuggestionFallback.Build(lastQuestion, language);
        }
    }
}

internal static class SuggestionNormalizer
{
    public static Dictionary<string, object?> Normalize(JsonDocument doc, string lastQuestion, string language)
    {
        var root = doc.RootElement;
        var suggestions = new List<Dictionary<string, object?>>();
        if (root.TryGetProperty("suggestions", out var arr) && arr.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in arr.EnumerateArray().Take(3))
            {
                if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("text", out _))
                    continue;
                suggestions.Add(new Dictionary<string, object?>
                {
                    ["type"] = item.TryGetProperty("type", out var t) ? t.GetString() ?? "highlight" : "highlight",
                    ["text"] = item.GetProperty("text").GetString() ?? string.Empty,
                    ["action"] = item.TryGetProperty("action", out var a) ? a.GetString() ?? string.Empty : string.Empty,
                    ["urgency"] = item.TryGetProperty("urgency", out var u) ? u.GetString() ?? "medium" : "medium",
                });
            }
        }

        var quickTopics = root.TryGetProperty("quick_topics", out var qt) && qt.ValueKind == JsonValueKind.Array
            ? qt.EnumerateArray().Select(e => e.GetString() ?? string.Empty).Where(s => s.Length > 0).Take(5).Cast<object>().ToList()
            : new List<object>();

        if (suggestions.Count == 0)
            return SuggestionFallback.Build(lastQuestion, language);

        var result = new Dictionary<string, object?>
        {
            ["suggestions"] = suggestions,
            ["quick_topics"] = quickTopics,
        };

        if (root.TryGetProperty("identified_question", out var iq))
            result["identified_question"] = iq.GetString();
        if (root.TryGetProperty("question_type", out var qtype))
            result["question_type"] = qtype.GetString();

        return result;
    }
}

internal static class SuggestionFallback
{
    public static Dictionary<string, object?> Build(string question, string language) => new()
    {
        ["suggestions"] = new List<object>
        {
            new Dictionary<string, object?>
            {
                ["type"] = "structure",
                ["text"] = "Start with a direct answer, then support it with one concise example.",
                ["action"] = "Answer first, then prove it.",
                ["urgency"] = "medium",
            },
        },
        ["quick_topics"] = new List<object> { "Direct answer", "Example", "Impact" },
        ["question_type"] = "general",
        ["identified_question"] = question,
    };
}
