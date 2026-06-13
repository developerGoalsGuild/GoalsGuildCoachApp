using System.Net;
using System.Text.Json;
using Coach.Agents.Llm;
using Coach.Agents.Practice;
using Coach.Core.Config;
using FluentAssertions;

namespace Coach.Agents.Tests;

public class MlxLlmClientAdapterTests
{
    public MlxLlmClientAdapterTests() => TestEnvironment.EnableDevMode();

    [Fact]
    public void Factory_CreatesMlxAdapter()
    {
        var settings = new Settings
        {
            LlmProvider = "mlx_lm",
            MlxLmMaxTokens = 128
        };
        var client = LlmClientFactory.Create(settings, new HttpClient(new StubHttpHandler(_ => LlmTestResponses.OkString("{}"))));
        client.GetType().Name.Should().Contain("Mlx");
    }
}

public class PracticeAgentExtendedTests
{
    public PracticeAgentExtendedTests() => TestEnvironment.EnableDevMode();

    [Fact]
    public void BuildQaPair_MapsEvaluationFields()
    {
        var agent = new InterviewAgent(new Settings(), new FakeLlmClient());
        var pair = agent.BuildQaPair(
            1,
            "behavioral",
            "Tell me about a challenge",
            "I solved a hard problem",
            new Dictionary<string, object?> { ["score"] = 8 },
            45.0,
            followUpAsked: true);

        pair.Score.Should().Be(8);
        pair.QuestionType.Should().Be("behavioral");
        pair.FollowUpAsked.Should().BeTrue();
    }

    [Fact]
    public async Task InterviewAgent_RunAsync_ReturnsEmptyDictionary()
    {
        var agent = new InterviewAgent(new Settings(), new FakeLlmClient());
        var result = await agent.RunAsync(new Dictionary<string, object?>());
        result.Should().BeEmpty();
    }

    [Fact]
    public async Task EvaluateAnswer_ClampsScore()
    {
        var fake = new FakeLlmClient
        {
            JsonHandler = (_, _, _, _) => JsonDocument.Parse("""{"score":99}""")
        };
        var agent = new InterviewAgent(new Settings(), fake);
        var result = await agent.EvaluateAnswerAsync(
            "Q", "behavioral", "Long enough answer for evaluation.",
            new Dictionary<string, object?> { ["language"] = "en" });
        result["score"].Should().Be(10);
    }
}

public class AnthropicClientExtendedTests
{
    public AnthropicClientExtendedTests() => TestEnvironment.EnableDevMode();

    [Fact]
    public async Task HealthCheckAsync_ReturnsFalseOnFailure()
    {
        var handler = new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        var client = new AnthropicClient(new HttpClient(handler), "key", "claude");
        (await client.HealthCheckAsync()).Should().BeFalse();
    }
}
