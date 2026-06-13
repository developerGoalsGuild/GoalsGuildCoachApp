using System.Text.Json;
using Coach.Agents.Llm;
using Coach.Agents.Prompts;
using Coach.Core.Config;
using Coach.Rag.Retrieval;

namespace Coach.Agents;

public sealed class SummaryAgent : BaseAgent
{
    public SummaryAgent(Settings settings, ILlmClient llmClient, RagRetriever? retriever = null)
        : base(settings, llmClient, retriever)
    {
    }

    public override async Task<IReadOnlyDictionary<string, object?>> RunAsync(IReadOnlyDictionary<string, object?> context, CancellationToken cancellationToken = default)
    {
        var transcript = context.GetValueOrDefault("full_transcript")?.ToString()?.Trim() ?? string.Empty;
        if (transcript.Length == 0)
            return EmptySummary("en");

        var language = DetectLanguage(context);
        var metadata = context.GetValueOrDefault("session_metadata") as IReadOnlyDictionary<string, object>
                         ?? new Dictionary<string, object>();
        var meetingType = metadata.TryGetValue("source", out var source) ? source?.ToString() ?? "meeting" : "meeting";
        var rag = await GetRagContextAsync($"{meetingType} interview preparation", 8, cancellationToken).ConfigureAwait(false);

        try
        {
            using var doc = await LlmClient.ParseJsonResponseAsync(
                AgentPrompts.SummaryUser(transcript, rag, metadata, language),
                AgentPrompts.SummarySystem(language),
                ResolveModelOverride("postcall_eval_model"),
                0.2,
                cancellationToken).ConfigureAwait(false);
            var summary = EmptySummary(language);
            foreach (var kv in JsonToDictionary(doc))
                summary[kv.Key] = kv.Value;
            summary["language"] = language;
            return summary;
        }
        catch
        {
            return EmptySummary(language);
        }
    }

    private static Dictionary<string, object?> EmptySummary(string language) => new()
    {
        ["executive_summary"] = string.Empty,
        ["key_points"] = new List<object>(),
        ["participants_noted"] = new List<object>(),
        ["meeting_type"] = "other",
        ["hr_assessment"] = string.Empty,
        ["tone"] = "neutral",
        ["language"] = language,
        ["notable_moments"] = new List<object>(),
    };
}

public sealed class ActionAgent : BaseAgent
{
    public ActionAgent(Settings settings, ILlmClient llmClient, RagRetriever? retriever = null)
        : base(settings, llmClient, retriever)
    {
    }

    public override async Task<IReadOnlyDictionary<string, object?>> RunAsync(IReadOnlyDictionary<string, object?> context, CancellationToken cancellationToken = default)
    {
        var summary = context.GetValueOrDefault("summary") as IReadOnlyDictionary<string, object?> ?? new Dictionary<string, object?>();
        var transcript = context.GetValueOrDefault("full_transcript")?.ToString() ?? string.Empty;
        var language = DetectLanguage(context);
        if (transcript.Length == 0 && string.IsNullOrWhiteSpace(summary.GetValueOrDefault("executive_summary")?.ToString()))
            return new Dictionary<string, object?> { ["actions"] = new List<object>() };

        var ragQuery = $"{summary.GetValueOrDefault("executive_summary")} post-interview follow-up actions";
        var rag = await GetRagContextAsync(ragQuery, 8, cancellationToken).ConfigureAwait(false);

        try
        {
            using var doc = await LlmClient.ParseJsonResponseAsync(
                AgentPrompts.ActionUser(summary, transcript, rag, language),
                AgentPrompts.ActionSystem(language),
                ResolveModelOverride("postcall_eval_model"),
                0.15,
                cancellationToken).ConfigureAwait(false);

            var actions = new List<Dictionary<string, object?>>();
            if (doc.RootElement.TryGetProperty("actions", out var arr) && arr.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in arr.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("title", out _))
                        continue;
                    actions.Add(new Dictionary<string, object?>
                    {
                        ["title"] = item.GetProperty("title").GetString() ?? string.Empty,
                        ["description"] = item.TryGetProperty("description", out var d) ? d.GetString() ?? string.Empty : string.Empty,
                        ["priority"] = item.TryGetProperty("priority", out var p) ? p.GetString() ?? "medium" : "medium",
                        ["type"] = item.TryGetProperty("type", out var t) ? t.GetString() ?? "followup" : "followup",
                        ["status"] = "todo",
                    });
                }
            }

            actions.Sort((a, b) => PriorityRank(a["priority"]?.ToString()).CompareTo(PriorityRank(b["priority"]?.ToString())));
            return new Dictionary<string, object?> { ["actions"] = actions };
        }
        catch
        {
            return new Dictionary<string, object?> { ["actions"] = new List<object>() };
        }
    }

    private static int PriorityRank(string? priority) => priority switch
    {
        "high" => 0,
        "low" => 2,
        _ => 1,
    };
}

public sealed class FeedbackAgent : BaseAgent
{
    public FeedbackAgent(Settings settings, ILlmClient llmClient, RagRetriever? retriever = null)
        : base(settings, llmClient, retriever)
    {
    }

    public override async Task<IReadOnlyDictionary<string, object?>> RunAsync(IReadOnlyDictionary<string, object?> context, CancellationToken cancellationToken = default)
    {
        var summary = context.GetValueOrDefault("summary") as IReadOnlyDictionary<string, object?> ?? new Dictionary<string, object?>();
        var actions = context.GetValueOrDefault("actions") as IReadOnlyList<object> ?? Array.Empty<object>();
        var transcript = context.GetValueOrDefault("full_transcript")?.ToString() ?? string.Empty;
        var language = DetectLanguage(context);
        var ragQuery = $"{summary.GetValueOrDefault("executive_summary")} {summary.GetValueOrDefault("hr_assessment")}";
        var rag = await GetRagContextAsync(ragQuery, 8, cancellationToken).ConfigureAwait(false);

        try
        {
            using var doc = await LlmClient.ParseJsonResponseAsync(
                AgentPrompts.FeedbackUser(summary, actions, transcript, rag, language),
                AgentPrompts.FeedbackSystem(language),
                ResolveModelOverride("postcall_eval_model"),
                0.2,
                cancellationToken).ConfigureAwait(false);

            var feedback = EmptyFeedback();
            foreach (var kv in JsonToDictionary(doc))
                feedback[kv.Key] = kv.Value;

            if (feedback.TryGetValue("overall_score", out var scoreObj) && int.TryParse(scoreObj?.ToString(), out var score))
                feedback["overall_score"] = Math.Clamp(score, 1, 10);
            else
                feedback["overall_score"] = 5;

            return feedback;
        }
        catch
        {
            return EmptyFeedback();
        }
    }

    private static Dictionary<string, object?> EmptyFeedback() => new()
    {
        ["overall_score"] = 5,
        ["score_breakdown"] = new Dictionary<string, object?>(),
        ["strengths"] = new List<object>(),
        ["improvements"] = new List<object>(),
        ["hr_compliance_notes"] = string.Empty,
        ["next_session_tips"] = new List<object>(),
        ["improvement_examples"] = new List<object>(),
    };
}
