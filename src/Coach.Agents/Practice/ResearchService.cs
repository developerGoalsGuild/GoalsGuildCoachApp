using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Coach.Agents.Llm;
using Coach.Agents.Prompts;

namespace Coach.Agents.Practice;

public interface IWebSearchClient
{
    Task<IReadOnlyList<string>> SearchAsync(string company, string role, CancellationToken cancellationToken = default);
}

public sealed partial class DuckDuckGoResearchService
{
    private static readonly string[] QueriesTemplate = ["culture", "interview", "news"];
    private readonly HttpClient _httpClient;
    private readonly ILlmClient _llmClient;

    public DuckDuckGoResearchService(HttpClient httpClient, ILlmClient llmClient)
    {
        _httpClient = httpClient;
        _llmClient = llmClient;
    }

    public async Task<IReadOnlyDictionary<string, object?>> ResearchAsync(string company, string role, string language = "en", CancellationToken cancellationToken = default)
    {
        var snippets = await SearchAsync(company, role, cancellationToken).ConfigureAwait(false);
        if (snippets.Count == 0)
            return EmptyResearch();

        var searchText = string.Join("\n\n", snippets)[..Math.Min(8000, string.Join("\n\n", snippets).Length)];
        var userPrompt = $"Company: {company}\nRole: {role}\n\nWeb search results:\n{searchText}";
        var system = language == "pt" ? ResearchPrompts.SystemPt : ResearchPrompts.SystemEn;

        try
        {
            using var doc = await _llmClient.ParseJsonResponseAsync(userPrompt, system, temperature: 0.2, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            var merged = EmptyResearch();
            foreach (var prop in doc.RootElement.EnumerateObject())
                merged[prop.Name] = prop.Value.ValueKind switch
                {
                    JsonValueKind.Array => prop.Value.EnumerateArray().Select(e => e.GetString() ?? string.Empty).Cast<object>().ToList(),
                    _ => prop.Value.GetString() ?? string.Empty,
                };
            return merged;
        }
        catch
        {
            return EmptyResearch();
        }
    }

    internal async Task<IReadOnlyList<string>> SearchAsync(string company, string role, CancellationToken cancellationToken)
    {
        var queries = new[]
        {
            $"{company} company culture values employees glassdoor",
            $"{role} {company} interview questions experience",
            $"{company} news recent",
        };

        var snippets = new List<string>();
        foreach (var query in queries)
        {
            try
            {
                using var response = await _httpClient.GetAsync(
                    $"https://html.duckduckgo.com/html/?q={Uri.EscapeDataString(query)}",
                    cancellationToken).ConfigureAwait(false);
                var html = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                foreach (Match match in SnippetRegex().Matches(html))
                {
                    var text = Regex.Replace(match.Groups[1].Value, "<.*?>", " ").Trim();
                    if (text.Length > 20)
                        snippets.Add(text);
                }
            }
            catch
            {
                // continue
            }
        }

        return snippets;
    }

    private static Dictionary<string, object?> EmptyResearch() => new()
    {
        ["company_overview"] = string.Empty,
        ["culture_notes"] = string.Empty,
        ["recent_news"] = string.Empty,
        ["likely_questions"] = new List<object>(),
    };

    [GeneratedRegex(@"class=""result__snippet"">(.*?)</a>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex SnippetRegex();
}

internal static class ResearchPrompts
{
    public const string SystemEn = """
        You are a research assistant helping a job candidate prepare for an interview.
        Respond ONLY with valid JSON:
        {"company_overview":"","culture_notes":"","recent_news":"","likely_questions":[]}
        """;

    public const string SystemPt = """
        Você é um assistente de pesquisa ajudando um candidato a se preparar para uma entrevista.
        Responda APENAS com JSON válido:
        {"company_overview":"","culture_notes":"","recent_news":"","likely_questions":[]}
        """;
}
