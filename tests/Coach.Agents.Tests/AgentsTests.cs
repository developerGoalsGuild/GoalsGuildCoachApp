using System.Text.Json;
using Coach.Agents;
using Coach.Agents.Llm;
using Coach.Agents.Practice;
using Coach.Core.Config;
using Coach.Licensing;

namespace Coach.Agents.Tests;

public sealed class FakeLlmClient : ILlmClient
{
    public Func<string, string, string, double, string>? GenerateHandler { get; set; }
    public Func<string, string, string, double, JsonDocument>? JsonHandler { get; set; }

    public Task<string> GenerateAsync(string prompt, string system = "", string? model = null, double temperature = 0.3, CancellationToken cancellationToken = default) =>
        Task.FromResult(GenerateHandler?.Invoke(prompt, system, model ?? "", temperature) ?? "{}");

    public Task<JsonDocument> ParseJsonResponseAsync(string prompt, string system, string? model = null, double temperature = 0.2, CancellationToken cancellationToken = default) =>
        Task.FromResult(JsonHandler?.Invoke(prompt, system, model ?? "", temperature) ?? JsonDocument.Parse("{}"));

    public Task<bool> HealthCheckAsync(CancellationToken cancellationToken = default) => Task.FromResult(true);

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

public class LlmJsonParserTests
{
    [Fact]
    public void ExtractJson_StripsMarkdownFence()
    {
        var raw = "```json\n{\"a\":1}\n```";
        var json = LlmJsonParser.ExtractJson(raw);
        Assert.Equal("{\"a\":1}", json);
    }
}

public class SuggestionAgentTests
{
    public SuggestionAgentTests()
    {
        Environment.SetEnvironmentVariable("GOALSGUILD_DEV_MODE", "1");
    }

    [Fact]
    public async Task Run_ReturnsFallback_WhenTranscriptTooShort()
    {
        var agent = new SuggestionAgent(new Settings(), new FakeLlmClient());
        var result = await agent.RunAsync(new Dictionary<string, object?>
        {
            ["recent_transcript"] = "short",
            ["last_question"] = "Tell me about yourself",
            ["language"] = "en",
        });

        Assert.True(result.ContainsKey("suggestions"));
    }

    [Fact]
    public async Task Run_ParsesSuggestions_FromLlm()
    {
        var fake = new FakeLlmClient
        {
            JsonHandler = (_, _, _, _) => JsonDocument.Parse("""
                {"suggestions":[{"text":"Use STAR","type":"structure"}],"quick_topics":["Context"]}
                """),
        };
        var agent = new SuggestionAgent(new Settings(), fake);
        var transcript = new string('x', 60);
        var result = await agent.RunAsync(new Dictionary<string, object?>
        {
            ["recent_transcript"] = transcript,
            ["language"] = "en",
        });

        var suggestions = result["suggestions"] as System.Collections.IList;
        Assert.NotNull(suggestions);
        Assert.NotEmpty(suggestions);
    }
}

public class SummaryAgentTests
{
    [Fact]
    public async Task Run_ReturnsEmpty_WhenNoTranscript()
    {
        Environment.SetEnvironmentVariable("GOALSGUILD_DEV_MODE", "1");
        var agent = new SummaryAgent(new Settings(), new FakeLlmClient());
        var result = await agent.RunAsync(new Dictionary<string, object?> { ["language"] = "en" });
        Assert.Equal(string.Empty, result["executive_summary"]);
    }
}

public class PracticeFlowControllerTests
{
    [Fact]
    public void QueueFollowUp_AddsFollowUpQuestion()
    {
        var controller = new PracticeFlowController();
        controller.Start(5);
        controller.QueueFollowUp(new Dictionary<string, object?> { ["needs_follow_up"] = true, ["follow_up"] = "Can you elaborate?" }, 1);
        var (_, pending) = controller.TotalDisplay();
        Assert.Equal(1, pending);
    }
}

public class CareerExporterTests
{
    [Fact]
    public void ToMarkdown_IncludesTitle()
    {
        var md = Coach.Agents.Career.CareerExporters.ToMarkdown("CV", new Dictionary<string, object?> { ["rewritten_cv"] = "Hello" });
        Assert.Contains("# CV", md);
    }
}

public class LlmClientFactoryTests
{
    [Fact]
    public void Create_ReturnsOllamaByDefault()
    {
        var client = LlmClientFactory.Create(new Settings());
        Assert.IsType<OllamaHttpClient>(client);
    }
}
