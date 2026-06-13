using System.Net;
using System.Text.Json;
using Coach.Agents.Llm;
using Coach.Core.Config;
using FluentAssertions;

namespace Coach.Agents.Tests;

public class LlmJsonParserExtendedTests
{
    [Fact]
    public void ExtractJson_ParsesPlainFence()
    {
        LlmJsonParser.ExtractJson("```\n{\"b\":2}\n```").Should().Be("{\"b\":2}");
    }

    [Fact]
    public void ExtractJson_ExtractsObjectFromProse()
    {
        LlmJsonParser.ExtractJson("Here is data {\"x\":1} trailing").Should().Be("{\"x\":1}");
    }

    [Fact]
    public void Parse_ReturnsDocument()
    {
        using var doc = LlmJsonParser.Parse("{\"ok\":true}");
        doc.RootElement.GetProperty("ok").GetBoolean().Should().BeTrue();
    }
}

public class LlmClientFactoryExtendedTests
{
    public LlmClientFactoryExtendedTests() => TestEnvironment.EnableDevMode();

    [Theory]
    [InlineData("openai", typeof(OpenAiCompatibleClient))]
    [InlineData("groq", typeof(OpenAiCompatibleClient))]
    [InlineData("openrouter", typeof(OpenAiCompatibleClient))]
    [InlineData("anthropic", typeof(AnthropicClient))]
    [InlineData("gemini", typeof(GeminiClient))]
    [InlineData("mlx_lm", typeof(OllamaHttpClient), "unknown-provider")]
    public void Create_ReturnsExpectedClient(string provider, Type expectedType, string? overrideProvider = null)
    {
        var settings = new Settings
        {
            LlmProvider = overrideProvider ?? provider,
            OpenAiApiKey = "k",
            GroqApiKey = "k",
            OpenRouterApiKey = "k",
            AnthropicApiKey = "k",
            GeminiApiKey = "k",
        };

        var client = LlmClientFactory.Create(settings, new HttpClient(new StubHttpHandler(_ => LlmTestResponses.OkString("{}"))));
        if (overrideProvider is not null)
            client.Should().BeOfType<OllamaHttpClient>();
        else if (provider is "mlx_lm")
            client.GetType().Name.Should().Contain("Mlx");
        else
            client.Should().BeOfType(expectedType);
    }
}

public class OllamaHttpClientTests
{
    public OllamaHttpClientTests() => TestEnvironment.EnableDevMode();

    [Fact]
    public async Task GenerateAsync_PostsToOllamaAndReturnsResponse()
    {
        var handler = new StubHttpHandler(req =>
        {
            req.RequestUri!.AbsoluteUri.Should().Contain("/api/generate");
            return LlmTestResponses.OkString("""{"response":"hello ollama"}""");
        });
        var client = new OllamaHttpClient(new HttpClient(handler), "http://localhost:11434", "mistral");

        var text = await client.GenerateAsync("prompt", "system");
        text.Should().Be("hello ollama");
    }

    [Fact]
    public async Task HealthCheckAsync_ReturnsTrueOnSuccess()
    {
        var handler = new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        var client = new OllamaHttpClient(new HttpClient(handler), "http://localhost:11434", "mistral");
        (await client.HealthCheckAsync()).Should().BeTrue();
    }

    [Fact]
    public async Task ParseJsonResponseAsync_RetriesOnInvalidJson()
    {
        var calls = 0;
        var handler = new StubHttpHandler(_ =>
        {
            calls++;
            return calls == 1
                ? LlmTestResponses.OkString("""{"response":"not json at all"}""")
                : LlmTestResponses.OkString("""{"response":"{\"ok\":true}"}""");
        });
        var client = new OllamaHttpClient(new HttpClient(handler), "http://localhost:11434", "mistral");
        using var doc = await client.ParseJsonResponseAsync("p", "s");
        doc.RootElement.GetProperty("ok").GetBoolean().Should().BeTrue();
    }
}

public class OpenAiCompatibleClientTests
{
    public OpenAiCompatibleClientTests() => TestEnvironment.EnableDevMode();

    [Fact]
    public async Task GenerateAsync_ParsesChatCompletion()
    {
        var payload = new { choices = new[] { new { message = new { content = "openai says hi" } } } };
        var client = new OpenAiCompatibleClient(
            new HttpClient(new StubHttpHandler(_ => LlmTestResponses.OkJson(payload))),
            "https://api.openai.com/v1", "key", "gpt-4o-mini", "openai");

        (await client.GenerateAsync("hello")).Should().Be("openai says hi");
    }

    [Fact]
    public async Task HealthCheckAsync_UsesModelsEndpoint()
    {
        var client = new OpenAiCompatibleClient(
            new HttpClient(new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK))),
            "https://api.openai.com/v1", "key", "gpt-4o-mini", "openai");
        (await client.HealthCheckAsync()).Should().BeTrue();
    }
}

public class AnthropicClientTests
{
    public AnthropicClientTests() => TestEnvironment.EnableDevMode();

    [Fact]
    public async Task GenerateAsync_ParsesAnthropicResponse()
    {
        var json = """{"content":[{"text":"anthropic reply"}]}""";
        var client = new AnthropicClient(
            new HttpClient(new StubHttpHandler(_ => LlmTestResponses.OkString(json))),
            "key", "claude");

        (await client.GenerateAsync("hello", "system")).Should().Be("anthropic reply");
    }
}

public class GeminiClientTests
{
    public GeminiClientTests() => TestEnvironment.EnableDevMode();

    [Fact]
    public async Task GenerateAsync_ParsesGeminiResponse()
    {
        var json = """{"candidates":[{"content":{"parts":[{"text":"gemini reply"}]}}]}""";
        var client = new GeminiClient(
            new HttpClient(new StubHttpHandler(_ => LlmTestResponses.OkString(json))),
            "key", "gemini-2.0-flash-lite");

        (await client.GenerateAsync("hello", "system")).Should().Be("gemini reply");
    }

    [Fact]
    public async Task HealthCheckAsync_ReturnsTrueOnSuccess()
    {
        var client = new GeminiClient(
            new HttpClient(new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK))),
            "key", "gemini-2.0-flash-lite");
        (await client.HealthCheckAsync()).Should().BeTrue();
    }
}
