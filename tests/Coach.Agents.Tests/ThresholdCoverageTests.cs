using System.Reflection;
using Coach.Agents.Llm;
using Coach.Agents.Practice;
using Coach.Core.Config;
using Coach.Mlx.Lm;
using FluentAssertions;

namespace Coach.Agents.Tests;

public class ThresholdCoverageTests
{
    public ThresholdCoverageTests() => TestEnvironment.EnableDevMode();

    [Fact]
    public async Task MlxLlmClientAdapter_DelegatesToMlxClient()
    {
        if (!Coach.Mlx.MlxPlatform.IsSupported)
            return;

        var mlx = new MlxLmClient("model-path", runner: new FakeMlxRunner { Response = "{\"text\":\"adapter\"}" });
        var adapter = new MlxLlmClientAdapter(mlx);

        (await adapter.GenerateAsync("prompt", "system")).Should().Be("adapter");
        (await adapter.HealthCheckAsync()).Should().BeTrue();
        await adapter.DisposeAsync();
    }

    [Fact]
    public void PracticeSession_ExposesLanguageAndSummaries()
    {
        var session = new PracticeSession(
            new Dictionary<string, object?>(),
            new Dictionary<string, object?>(),
            [
                new Dictionary<string, object?> { ["id"] = 1, ["question"] = "Q1", ["type"] = "technical" },
                new Dictionary<string, object?> { ["id"] = 2, ["question"] = "Q2", ["type"] = "behavioral" }
            ]);

        session.Language.Should().Be("en");
        session.QuestionsAnswered.Should().Be(0);
        session.AverageScore.Should().Be(0);
        session.NextPlannedQuestion()!["question"].Should().Be("Q1");
        session.NextPlannedQuestion()!["question"].Should().Be("Q2");
        session.NextPlannedQuestion().Should().BeNull();

        session.AdvanceQuestion();
        session.QaPairs.Add(new QaPair(
            1, "technical", "Q1", "A1", 6,
            new Dictionary<string, bool> { ["situation"] = true },
            ["clear"],
            ["more detail"],
            true,
            12.5,
            "quote",
            "better"));

        session.AverageScore.Should().Be(6);
        session.ToTranscriptText().Should().Contain("Q: Q1").And.Contain("A: A1");
        session.ToQaSummary().Should().Contain("[technical] score 6/10");
    }

    [Fact]
    public void QaPair_StoresOptionalImprovementFields()
    {
        var pair = new QaPair(
            2, "culture", "Why us?", "Because", 7,
            new Dictionary<string, bool>(),
            [],
            [],
            false,
            20,
            "original quote",
            "improved answer");

        pair.ImprovementQuote.Should().Be("original quote");
        pair.ImprovementBetter.Should().Be("improved answer");
    }

    [Fact]
    public void PracticeFlowController_SkipsInvalidFollowUps()
    {
        var controller = new PracticeFlowController();
        controller.Start(2);
        controller.QueueFollowUp(new Dictionary<string, object?> { ["needs_follow_up"] = false }, 1);
        controller.QueueFollowUp(new Dictionary<string, object?> { ["needs_follow_up"] = true, ["follow_up"] = "  " }, 1);
        controller.TotalDisplay().PendingFollowups.Should().Be(0);
    }

    internal sealed class FakeMlxRunner : IMlxProcessRunner
    {
        public string Response { get; set; } = "{}";
        public Task<string> RunAsync(string script, string stdinJson, CancellationToken cancellationToken = default) =>
            Task.FromResult(Response);
    }
}
