using System.Net;
using System.Text.Json;
using Coach.Agents.Llm;
using Coach.Agents.Practice;
using Coach.Agents.Prompts;
using Coach.Core.Config;
using Coach.Rag.Retrieval;
using Coach.Rag.Storage;
using FluentAssertions;

namespace Coach.Agents.Tests;

public class PostCallAgentsTests
{
    public PostCallAgentsTests() => TestEnvironment.EnableDevMode();

    [Fact]
    public async Task ActionAgent_ReturnsEmpty_WhenNoContent()
    {
        var agent = new ActionAgent(new Settings(), new FakeLlmClient());
        var result = await agent.RunAsync(new Dictionary<string, object?> { ["language"] = "en" });
        ((List<object>)result["actions"]!).Should().BeEmpty();
    }

    [Fact]
    public async Task ActionAgent_SortsByPriority()
    {
        var fake = new FakeLlmClient
        {
            JsonHandler = (_, _, _, _) => JsonDocument.Parse("""
                {"actions":[
                  {"title":"Low","priority":"low"},
                  {"title":"High","priority":"high"},
                  {"title":"Med","priority":"medium"}
                ]}
                """)
        };
        var agent = new ActionAgent(new Settings(), fake);
        var result = await agent.RunAsync(new Dictionary<string, object?>
        {
            ["full_transcript"] = new string('x', 100),
            ["summary"] = new Dictionary<string, object?> { ["executive_summary"] = "Summary" },
            ["language"] = "en"
        });
        var actions = result["actions"].Should().BeAssignableTo<System.Collections.IList>().Subject;
        var typed = actions.Cast<Dictionary<string, object?>>().ToList();
        typed[0]["title"].Should().Be("High");
        typed[^1]["title"].Should().Be("Low");
    }

    [Fact]
    public async Task FeedbackAgent_ClampsScore()
    {
        var fake = new FakeLlmClient
        {
            JsonHandler = (_, _, _, _) => JsonDocument.Parse("""{"overall_score":99,"strengths":[]}""")
        };
        var agent = new FeedbackAgent(new Settings(), fake);
        var result = await agent.RunAsync(new Dictionary<string, object?>
        {
            ["full_transcript"] = "transcript",
            ["summary"] = new Dictionary<string, object?> { ["executive_summary"] = "Summary", ["hr_assessment"] = "Good" },
            ["actions"] = Array.Empty<object>(),
            ["language"] = "en"
        });
        result["overall_score"].Should().Be(10);
    }

    [Fact]
    public async Task SummaryAgent_ReturnsParsedSummary()
    {
        var fake = new FakeLlmClient
        {
            JsonHandler = (_, _, _, _) => JsonDocument.Parse("""
                {"executive_summary":"Done","key_points":["A"],"meeting_type":"interview"}
                """)
        };
        var agent = new SummaryAgent(new Settings(), fake);
        var result = await agent.RunAsync(new Dictionary<string, object?>
        {
            ["full_transcript"] = new string('x', 100),
            ["session_metadata"] = new Dictionary<string, object> { ["source"] = "meet" },
            ["language"] = "en"
        });
        result["executive_summary"].Should().Be("Done");
    }
}

public class PracticeAgentsTests
{
    public PracticeAgentsTests() => TestEnvironment.EnableDevMode();

    [Fact]
    public async Task InterviewAgent_GeneratesQuestionPlan_FromLlm()
    {
        var fake = new FakeLlmClient
        {
            JsonHandler = (_, _, _, _) => JsonDocument.Parse("""
                {"questions":[{"id":1,"type":"behavioral","question":"Tell me about a challenge"}]}
                """)
        };
        var agent = new InterviewAgent(new Settings(), fake);
        var plan = await agent.GenerateQuestionPlanAsync(
            new Dictionary<string, object?> { ["company"] = "Acme", ["role"] = "Engineer", ["planned_time"] = "20", ["language"] = "en" },
            new Dictionary<string, object?> { ["company_overview"] = "Tech company" });

        plan.Should().NotBeEmpty();
        plan[0]["question"].Should().NotBeNull();
    }

    [Fact]
    public async Task InterviewAgent_UsesFallbackQuestions_WhenLlmFails()
    {
        var fake = new FakeLlmClient { JsonHandler = (_, _, _, _) => throw new InvalidOperationException() };
        var agent = new InterviewAgent(new Settings(), fake);
        var setup = new Dictionary<string, object?> { ["company"] = "Acme", ["role"] = "Engineer", ["planned_time"] = "12" };
        var plan = await agent.GenerateQuestionPlanAsync(setup, new Dictionary<string, object?>());
        plan.Should().NotBeEmpty();
    }

    [Fact]
    public async Task InterviewAgent_EvaluateAnswer_ReturnsScore()
    {
        var path = Path.Combine(TestEnvironment.CreateTempDirectory(), "rag.db");
        var store = new SqliteVectorStore(path);
        store.Initialize();
        var retriever = new RagRetriever(new FakeEmbedder(), store);
        var fake = new FakeLlmClient
        {
            JsonHandler = (_, _, _, _) => JsonDocument.Parse("""{"score":7,"needs_follow_up":true,"follow_up":"Elaborate?"}""")
        };
        var agent = new InterviewAgent(new Settings(), fake, retriever);
        var result = await agent.EvaluateAnswerAsync(
            "Tell me about yourself",
            "behavioral",
            "I have ten years of experience building software products.",
            new Dictionary<string, object?> { ["company"] = "Acme", ["role"] = "Engineer", ["language"] = "en" });

        result["score"].Should().Be(7);
    }

    [Fact]
    public async Task InterviewAgent_EvaluateAnswer_ReturnsEmpty_WhenAnswerBlank()
    {
        var agent = new InterviewAgent(new Settings(), new FakeLlmClient());
        var result = await agent.EvaluateAnswerAsync("Q", "behavioral", "  ", new Dictionary<string, object?>());
        result["score"].Should().Be(5);
    }

    [Fact]
    public void PracticeSession_TracksQuestionsAndScores()
    {
        var session = new PracticeSession(
            new Dictionary<string, object?> { ["language"] = "en" },
            new Dictionary<string, object?>(),
            [new Dictionary<string, object?> { ["id"] = 1, ["question"] = "Q1", ["type"] = "behavioral" }]);

        session.NextPlannedQuestion().Should().NotBeNull();
        session.QaPairs.Add(new QaPair(1, "behavioral", "Q1", "A1", 8, new Dictionary<string, bool>(), [], [], false, 30));
        session.AverageScore.Should().Be(8);
        session.ToTranscriptText().Should().Contain("Q: Q1");
    }

    [Fact]
    public void PracticeFlowController_ReturnsFollowUpNext()
    {
        var controller = new PracticeFlowController();
        var session = new PracticeSession(new Dictionary<string, object?>(), new Dictionary<string, object?>(), []);
        controller.Start(3);
        controller.QueueFollowUp(new Dictionary<string, object?> { ["needs_follow_up"] = true, ["follow_up"] = "More detail?" }, 1);
        var next = controller.NextQuestion(session);
        next.Should().NotBeNull();
        next!["type"].Should().Be("follow_up");
    }

    [Fact]
    public async Task InterviewAgent_GenerateSessionReport_ReturnsSummary()
    {
        var fake = new FakeLlmClient
        {
            JsonHandler = (_, _, _, _) => JsonDocument.Parse("""
                {
                  "executive_summary":"Solid practice session",
                  "overall_score":8,
                  "strengths":["Clear structure"],
                  "improvements":["Add metrics"]
                }
                """)
        };
        var agent = new InterviewAgent(new Settings(), fake);
        var session = new PracticeSession(
            new Dictionary<string, object?> { ["company"] = "Acme", ["role"] = "Engineer", ["language"] = "en" },
            new Dictionary<string, object?>(),
            []);
        session.AddQaPair(new QaPair(1, "behavioral", "Q1", "A1", 8, new Dictionary<string, bool>(), [], [], false, 20));

        var (summary, feedback, actions) = await agent.GenerateSessionReportAsync(session);
        summary["executive_summary"].Should().Be("Solid practice session");
        feedback["overall_score"].Should().Be(8);
        actions.Should().NotBeEmpty();
    }

    [Fact]
    public void PracticeFlowController_SkipQuestion_AdvancesPlan()
    {
        var controller = new PracticeFlowController();
        var session = new PracticeSession(
            new Dictionary<string, object?>(),
            new Dictionary<string, object?>(),
            [
                new Dictionary<string, object?> { ["id"] = 1, ["question"] = "Q1", ["type"] = "behavioral" },
                new Dictionary<string, object?> { ["id"] = 2, ["question"] = "Q2", ["type"] = "technical" }
            ]);
        controller.Start(2);
        var skipped = controller.SkipQuestion(session);
        skipped.Should().NotBeNull();
        skipped!["id"].Should().Be(2);
    }

    [Fact]
    public async Task DuckDuckGoResearchService_ReturnsEmpty_WhenNoSnippets()
    {
        var handler = new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("<html><body>no snippets</body></html>")
        });
        var service = new DuckDuckGoResearchService(new HttpClient(handler), new FakeLlmClient());
        var result = await service.ResearchAsync("Acme", "Engineer");
        result["company_overview"].Should().Be(string.Empty);
    }

    [Fact]
    public async Task DuckDuckGoResearchService_SynthesizesFromSnippets()
    {
        var html = """<a class="result__snippet">Acme builds great products for enterprise customers worldwide</a>""";
        var handler = new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(html) });
        var fake = new FakeLlmClient
        {
            JsonHandler = (_, _, _, _) => JsonDocument.Parse("""
                {"company_overview":"Overview","culture_notes":"Culture","recent_news":"News","likely_questions":["Q1"]}
                """)
        };
        var service = new DuckDuckGoResearchService(new HttpClient(handler), fake);
        var result = await service.ResearchAsync("Acme", "Engineer", "en");
        result["company_overview"].Should().Be("Overview");
    }
}

public class AgentPromptsTests
{
    [Theory]
    [InlineData("en")]
    [InlineData("pt")]
    [InlineData("es")]
    [InlineData("fr")]
    public void SystemPromptLoader_LoadsEmbeddedPrompts(string language)
    {
        AgentPrompts.SummarySystem(language).Should().NotBeNullOrWhiteSpace();
        AgentPrompts.SuggestionSystem(language).Should().NotBeNullOrWhiteSpace();
        AgentPrompts.CvReshapeSystem(language).Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void SystemPromptLoader_NormalizesLanguage()
    {
        SystemPromptLoader.NormalizeLanguage("pt-BR").Should().Be("en");
        SystemPromptLoader.NormalizeLanguage("es").Should().Be("es");
    }

    [Fact]
    public void AgentPrompts_BuildUserPrompts()
    {
        AgentPrompts.SuggestionUser("transcript", "rag", "en", "question?").Should().Contain("transcript");
        AgentPrompts.SummaryUser("full", "rag", new Dictionary<string, object>(), "en").Should().Contain("full");
    }
}
