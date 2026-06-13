using System.Text.Json;
using Coach.Agents.Llm;
using Coach.Core.Config;
using Coach.Licensing;
using Coach.Rag.Retrieval;

namespace Coach.Agents;

public abstract class BaseAgent
{
    protected BaseAgent(Settings settings, ILlmClient llmClient, RagRetriever? retriever = null)
    {
        Settings = settings;
        LlmClient = llmClient;
        Retriever = retriever;
    }

    protected Settings Settings { get; }
    protected ILlmClient LlmClient { get; }
    protected RagRetriever? Retriever { get; }

    public abstract Task<IReadOnlyDictionary<string, object?>> RunAsync(IReadOnlyDictionary<string, object?> context, CancellationToken cancellationToken = default);

    protected async Task<string> GetRagContextAsync(string query, int? topK = null, CancellationToken cancellationToken = default)
    {
        InlineLicenseGuard();
        if (Retriever is null)
            return string.Empty;
        return await Retriever.GetContextForPromptAsync(query, topK ?? Settings.RagTopK, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    protected static string DetectLanguage(IReadOnlyDictionary<string, object?> context) =>
        Prompts.SystemPromptLoader.NormalizeLanguage(context.GetValueOrDefault("language")?.ToString());

    protected void InlineLicenseGuard() => LicenseGuard.AssertLicensed(Settings);

    protected string? ResolveModelOverride(string settingName) =>
        settingName switch
        {
            "online_eval_model" => string.IsNullOrWhiteSpace(Settings.OnlineEvalModel) ? null : Settings.OnlineEvalModel,
            "postcall_eval_model" => string.IsNullOrWhiteSpace(Settings.PostcallEvalModel) ? null : Settings.PostcallEvalModel,
            _ => null,
        };

    protected static Dictionary<string, object?> JsonToDictionary(JsonDocument doc)
    {
        var dict = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var prop in doc.RootElement.EnumerateObject())
            dict[prop.Name] = JsonElementToObject(prop.Value);
        return dict;
    }

    private static object? JsonElementToObject(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Object => element.EnumerateObject().ToDictionary(p => p.Name, p => JsonElementToObject(p.Value)),
        JsonValueKind.Array => element.EnumerateArray().Select(JsonElementToObject).ToList(),
        JsonValueKind.String => element.GetString(),
        JsonValueKind.Number => element.TryGetInt64(out var l) ? l : element.GetDouble(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Null => null,
        _ => element.ToString(),
    };
}
