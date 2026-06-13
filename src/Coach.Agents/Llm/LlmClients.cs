using System.Net.Http.Json;
using System.Text.Json;
using Coach.Core.Config;
using Coach.Licensing;
using Coach.Mlx.Lm;

namespace Coach.Agents.Llm;

public interface ILlmClient : IAsyncDisposable
{
    Task<string> GenerateAsync(string prompt, string system = "", string? model = null, double temperature = 0.3, CancellationToken cancellationToken = default);
    Task<JsonDocument> ParseJsonResponseAsync(string prompt, string system, string? model = null, double temperature = 0.2, CancellationToken cancellationToken = default);
    Task<bool> HealthCheckAsync(CancellationToken cancellationToken = default);
}

public static class LlmProviderDefaults
{
    public static readonly IReadOnlyDictionary<string, string> Models = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["ollama"] = "mistral:7b-instruct",
        ["mlx_lm"] = "mlx-community/Llama-3.2-3B-Instruct-4bit",
        ["openai"] = "gpt-4o-mini",
        ["anthropic"] = "claude-3-5-haiku-20241022",
        ["gemini"] = "gemini-2.0-flash-lite",
        ["groq"] = "llama-3.3-70b-versatile",
        ["openrouter"] = "meta-llama/llama-3.1-8b-instruct:free",
    };
}

public static class LlmJsonParser
{
    public static string ExtractJson(string raw)
    {
        var clean = raw.Trim();
        if (clean.Contains("```json", StringComparison.Ordinal))
            return clean.Split("```json")[1].Split("```")[0].Trim();
        if (clean.Contains("```", StringComparison.Ordinal))
            return clean.Split("```")[1].Split("```")[0].Trim();

        var start = clean.IndexOf('{');
        var end = clean.LastIndexOf('}');
        if (start >= 0 && end > start)
            return clean[start..(end + 1)];

        return clean;
    }

    public static JsonDocument Parse(string raw) => JsonDocument.Parse(ExtractJson(raw));
}

public static class LlmClientFactory
{
    public static ILlmClient Create(Settings settings, HttpClient? httpClient = null)
    {
        httpClient ??= new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        var provider = (settings.LlmProvider ?? "ollama").Trim().ToLowerInvariant();
        var model = string.IsNullOrWhiteSpace(settings.LlmModel)
            ? LlmProviderDefaults.Models.GetValueOrDefault(provider, LlmProviderDefaults.Models["ollama"])
            : settings.LlmModel;

        return provider switch
        {
            "ollama" => new OllamaHttpClient(httpClient, settings.OllamaBaseUrl, model),
            "mlx_lm" or "mlx-lm" => new MlxLlmClientAdapter(new MlxLmClient(
                model,
                settings.MlxLmMaxTokens)),
            "openai" => new OpenAiCompatibleClient(httpClient, settings.OpenAiBaseUrl, settings.OpenAiApiKey, model, "openai"),
            "groq" => new OpenAiCompatibleClient(httpClient, "https://api.groq.com/openai/v1", settings.GroqApiKey, model, "groq"),
            "openrouter" => new OpenAiCompatibleClient(httpClient, "https://openrouter.ai/api/v1", settings.OpenRouterApiKey, model, "openrouter"),
            "anthropic" => new AnthropicClient(httpClient, settings.AnthropicApiKey, model),
            "gemini" => new GeminiClient(httpClient, settings.GeminiApiKey, model),
            _ => new OllamaHttpClient(httpClient, settings.OllamaBaseUrl, LlmProviderDefaults.Models["ollama"]),
        };
    }
}

public abstract class LicensedLlmClientBase : ILlmClient
{
    public abstract Task<string> GenerateAsync(string prompt, string system = "", string? model = null, double temperature = 0.3, CancellationToken cancellationToken = default);

    public async Task<JsonDocument> ParseJsonResponseAsync(string prompt, string system, string? model = null, double temperature = 0.2, CancellationToken cancellationToken = default)
    {
        LicenseGuard.AssertLicensed();
        var attempts = 2;
        string raw = string.Empty;
        for (var attempt = 0; attempt < attempts; attempt++)
        {
            raw = await GenerateAsync(prompt, system, model, temperature, cancellationToken).ConfigureAwait(false);
            try
            {
                return LlmJsonParser.Parse(raw);
            }
            catch (JsonException) when (attempt < attempts - 1)
            {
                continue;
            }
        }

        return LlmJsonParser.Parse(raw);
    }

    public abstract Task<bool> HealthCheckAsync(CancellationToken cancellationToken = default);
    public virtual ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

public sealed class OllamaHttpClient : LicensedLlmClientBase
{
    private readonly HttpClient _httpClient;
    private readonly string _baseUrl;
    private readonly string _defaultModel;

    public OllamaHttpClient(HttpClient httpClient, string baseUrl, string defaultModel)
    {
        _httpClient = httpClient;
        _baseUrl = baseUrl.TrimEnd('/');
        _defaultModel = defaultModel;
    }

    public override async Task<string> GenerateAsync(string prompt, string system = "", string? model = null, double temperature = 0.3, CancellationToken cancellationToken = default)
    {
        LicenseGuard.AssertLicensed();
        var payload = new Dictionary<string, object?>
        {
            ["model"] = model ?? _defaultModel,
            ["prompt"] = prompt,
            ["stream"] = false,
            ["options"] = new { temperature },
        };
        if (!string.IsNullOrWhiteSpace(system))
            payload["system"] = system;

        using var response = await _httpClient.PostAsJsonAsync($"{_baseUrl}/api/generate", payload, cancellationToken)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var data = await response.Content.ReadFromJsonAsync<OllamaGenerateResponse>(cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return data?.Response ?? string.Empty;
    }

    public override async Task<bool> HealthCheckAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await _httpClient.GetAsync($"{_baseUrl}/api/tags", cancellationToken).ConfigureAwait(false);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    private sealed class OllamaGenerateResponse
    {
        public string Response { get; set; } = string.Empty;
    }
}

public sealed class OpenAiCompatibleClient : LicensedLlmClientBase
{
    private readonly HttpClient _httpClient;
    private readonly string _baseUrl;
    private readonly string _apiKey;
    private readonly string _defaultModel;
    private readonly string _provider;

    public OpenAiCompatibleClient(HttpClient httpClient, string baseUrl, string apiKey, string defaultModel, string provider)
    {
        _httpClient = httpClient;
        _baseUrl = baseUrl.TrimEnd('/');
        _apiKey = apiKey;
        _defaultModel = defaultModel;
        _provider = provider;
    }

    public override async Task<string> GenerateAsync(string prompt, string system = "", string? model = null, double temperature = 0.3, CancellationToken cancellationToken = default)
    {
        LicenseGuard.AssertLicensed();
        var messages = new List<object>();
        if (!string.IsNullOrWhiteSpace(system))
            messages.Add(new { role = "system", content = system });
        messages.Add(new { role = "user", content = prompt });

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{_baseUrl}/chat/completions");
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _apiKey);
        request.Content = JsonContent.Create(new
        {
            model = model ?? _defaultModel,
            messages,
            temperature,
        });

        using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString() ?? string.Empty;
    }

    public override async Task<bool> HealthCheckAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"{_baseUrl}/models");
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _apiKey);
            using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }
}

public sealed class AnthropicClient : LicensedLlmClientBase
{
    private readonly HttpClient _httpClient;
    private readonly string _apiKey;
    private readonly string _defaultModel;

    public AnthropicClient(HttpClient httpClient, string apiKey, string defaultModel)
    {
        _httpClient = httpClient;
        _apiKey = apiKey;
        _defaultModel = defaultModel;
    }

    public override async Task<string> GenerateAsync(string prompt, string system = "", string? model = null, double temperature = 0.3, CancellationToken cancellationToken = default)
    {
        LicenseGuard.AssertLicensed();
        var payload = new Dictionary<string, object?>
        {
            ["model"] = model ?? _defaultModel,
            ["max_tokens"] = 4096,
            ["temperature"] = temperature,
            ["messages"] = new[] { new { role = "user", content = prompt } },
        };
        if (!string.IsNullOrWhiteSpace(system))
            payload["system"] = system;

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.anthropic.com/v1/messages");
        request.Headers.Add("x-api-key", _apiKey);
        request.Headers.Add("anthropic-version", "2023-06-01");
        request.Content = JsonContent.Create(payload);

        using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return doc.RootElement.GetProperty("content")[0].GetProperty("text").GetString() ?? string.Empty;
    }

    public override async Task<bool> HealthCheckAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await GenerateAsync("Reply with the single word: ok", temperature: 0, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            return !string.IsNullOrWhiteSpace(result);
        }
        catch
        {
            return false;
        }
    }
}

public sealed class GeminiClient : LicensedLlmClientBase
{
    private readonly HttpClient _httpClient;
    private readonly string _apiKey;
    private readonly string _defaultModel;

    public GeminiClient(HttpClient httpClient, string apiKey, string defaultModel)
    {
        _httpClient = httpClient;
        _apiKey = apiKey;
        _defaultModel = defaultModel;
    }

    public override async Task<string> GenerateAsync(string prompt, string system = "", string? model = null, double temperature = 0.3, CancellationToken cancellationToken = default)
    {
        LicenseGuard.AssertLicensed();
        var selectedModel = model ?? _defaultModel;
        var payload = new Dictionary<string, object?>
        {
            ["contents"] = new[] { new { role = "user", parts = new[] { new { text = prompt } } } },
            ["generationConfig"] = new { temperature },
        };
        if (!string.IsNullOrWhiteSpace(system))
            payload["system_instruction"] = new { parts = new[] { new { text = system } } };

        using var response = await _httpClient.PostAsJsonAsync(
            $"https://generativelanguage.googleapis.com/v1beta/models/{selectedModel}:generateContent?key={_apiKey}",
            payload,
            cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return doc.RootElement.GetProperty("candidates")[0].GetProperty("content").GetProperty("parts")[0].GetProperty("text").GetString() ?? string.Empty;
    }

    public override async Task<bool> HealthCheckAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await _httpClient.GetAsync(
                $"https://generativelanguage.googleapis.com/v1beta/models?key={_apiKey}",
                cancellationToken).ConfigureAwait(false);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }
}

internal sealed class MlxLlmClientAdapter : LicensedLlmClientBase
{
    private readonly MlxLmClient _client;

    public MlxLlmClientAdapter(MlxLmClient client) => _client = client;

    public override Task<string> GenerateAsync(string prompt, string system = "", string? model = null, double temperature = 0.3, CancellationToken cancellationToken = default)
    {
        LicenseGuard.AssertLicensed();
        return _client.GenerateAsync(prompt, system, temperature, cancellationToken);
    }

    public override Task<bool> HealthCheckAsync(CancellationToken cancellationToken = default) =>
        _client.HealthCheckAsync(cancellationToken);

    public override ValueTask DisposeAsync() => _client.DisposeAsync();
}
