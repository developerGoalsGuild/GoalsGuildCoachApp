using Coach.App.Services;
using FluentAssertions;
using System.Text.Json;
using Xunit;

namespace Coach.App.Tests;

public class ReviewContentHelperTests
{
    [Fact]
    public void ParseTranscriptQa_ExtractsOtherMePairs()
    {
        var transcript = """
            [00:01] [Other] Tell me about yourself
            [00:02] [Me] I am a software engineer
            [00:03] [Other] Why this company?
            [00:04] [Me] Mission alignment
            """;

        var pairs = ReviewContentHelper.ParseTranscriptQa(transcript);
        pairs.Should().HaveCount(2);
        pairs[0].Question.Should().Contain("yourself");
        pairs[0].Answer.Should().Contain("software engineer");
    }

    [Fact]
    public void FormatSummaryText_IncludesNotableMoments()
    {
        var summary = new Dictionary<string, object?>
        {
            ["executive_summary"] = "Strong call",
            ["notable_moments"] = System.Text.Json.JsonSerializer.SerializeToElement(new[]
            {
                new { moment = "[01:00]", what = "STAR answer", significance = "Clear structure" }
            })
        };

        var text = ReviewContentHelper.FormatSummaryText(summary);
        text.Should().Contain("Strong call");
        text.Should().Contain("Notable moments");
        text.Should().Contain("STAR answer");
    }

    [Fact]
    public void FormatFeedbackText_RendersStructuredSections_NotJson()
    {
        var feedback = new Dictionary<string, object?>
        {
            ["overall_score"] = 8,
            ["score_breakdown"] = JsonSerializer.SerializeToElement(new
            {
                clarity = 8,
                structure = 7
            }),
            ["strengths"] = JsonSerializer.SerializeToElement(new[] { "Clear STAR answers", "Good rapport" }),
            ["improvements"] = JsonSerializer.SerializeToElement(new[] { "Add more metrics" }),
            ["next_session_tips"] = JsonSerializer.SerializeToElement(new[] { "Prepare 3 leadership stories" }),
            ["improvement_examples"] = JsonSerializer.SerializeToElement(new[]
            {
                new
                {
                    timestamp = "[05:32]",
                    topic = "Structure",
                    quote_from_call = "I think I'm good at leading teams",
                    issue = "Vague opener",
                    better_example = "In my last role I led a team of five engineers..."
                }
            })
        };

        var text = ReviewContentHelper.FormatFeedbackText(feedback);

        text.Should().NotContain("{");
        text.Should().NotContain("\"overall_score\"");
        text.Should().Contain("Score breakdown:");
        text.Should().Contain("clarity: 8/10");
        text.Should().Contain("Strengths");
        text.Should().Contain("Clear STAR answers");
        text.Should().Contain("Areas for Improvement");
        text.Should().Contain("Add more metrics");
        text.Should().Contain("Tips for Next Time");
        text.Should().Contain("You said:");
        text.Should().Contain("I think I'm good at leading teams");
        text.Should().Contain("Better:");
    }

    [Fact]
    public void BuildQuestions_LoadsQaPairsJson_ForPracticeSessions()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"gg-qa-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "qa_pairs.json"), """
                {
                  "qa_pairs": [
                    {
                      "question": "Tell me about yourself",
                      "answer": "I am a software engineer",
                      "improvement_better": "I have eight years building backend systems..."
                    }
                  ]
                }
                """);

            var rows = ReviewContentHelper.BuildQuestions(dir, new Dictionary<string, object?>());
            rows.Should().HaveCount(1);
            rows[0].Question.Should().Contain("yourself");
            rows[0].Answer.Should().Contain("software engineer");
            rows[0].BetterAnswer.Should().Contain("eight years");
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void BuildQuestions_EnrichesTranscriptAnswers_FromImprovementExamples()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"gg-qa-enrich-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "transcript.txt"), """
                [00:01] [Other] Why this company?
                [00:02] [Me] I think the mission is cool
                """);

            var feedback = new Dictionary<string, object?>
            {
                ["improvement_examples"] = JsonSerializer.SerializeToElement(new[]
                {
                    new
                    {
                        quote_from_call = "I think the mission is cool",
                        better_example = "Your mission around developer productivity aligns with my last role..."
                    }
                })
            };

            var rows = ReviewContentHelper.BuildQuestions(dir, feedback);
            rows.Should().HaveCount(1);
            rows[0].BetterAnswer.Should().Contain("developer productivity");
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void BuildQuestions_FallsBackToImprovementExamples_WhenNoTranscript()
    {
        var feedback = new Dictionary<string, object?>
        {
            ["improvement_examples"] = JsonSerializer.SerializeToElement(new[]
            {
                new
                {
                    timestamp = "[05:32]",
                    quote_from_call = "I led a team",
                    better_example = "In my last role I led a team of five engineers..."
                }
            })
        };

        var rows = ReviewContentHelper.BuildQuestions(null, feedback);
        rows.Should().HaveCount(1);
        rows[0].Question.Should().Be("[05:32]");
        rows[0].Answer.Should().Contain("led a team");
        rows[0].BetterAnswer.Should().Contain("five engineers");
    }

    [Fact]
    public void NormalizeActions_PreservesFullActionDictionary()
    {
        var actions = new List<object>
        {
            new Dictionary<string, object?>
            {
                ["title"] = "Follow up",
                ["candidate_response"] = "I'll send metrics",
                ["why_better"] = "Quantify impact",
                ["priority"] = "high"
            }
        };

        var normalized = ReviewContentHelper.NormalizeActions(actions);
        normalized.Should().HaveCount(1);
        normalized[0]["candidate_response"].Should().Be("I'll send metrics");
        normalized[0]["why_better"].Should().Be("Quantify impact");
    }

    [Fact]
    public void LoadReflection_ReadsManifestEngagementFields()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"gg-reflect-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var manifest = """
                {
                  "session_metadata": {
                    "engagement": {
                      "reflection": {
                        "went_better": "Clearer STAR answers",
                        "change_next": "Slow down at the end"
                      }
                    }
                  }
                }
                """;
            File.WriteAllText(Path.Combine(dir, "manifest.json"), manifest);

            var (wentBetter, changeNext, enabled) = ReviewContentHelper.LoadReflection(dir);
            wentBetter.Should().Be("Clearer STAR answers");
            changeNext.Should().Be("Slow down at the end");
            enabled.Should().BeTrue();
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
