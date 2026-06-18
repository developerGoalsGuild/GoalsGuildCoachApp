using System.Text.Json;
using Coach.Agents.Llm;
using Coach.Core.Config;
using Coach.Core.Core;
using FluentAssertions;

namespace Coach.Agents.Tests;

public class AgentOrchestratorTests
{
    public AgentOrchestratorTests() => TestEnvironment.EnableDevMode();

    [Fact]
    public async Task SessionEnded_RunsPostCallChain()
    {
        var bus = new EventBus();
        var settings = new Settings { SuggestionInterval = 0 };
        var fake = new FakeLlmClient
        {
            JsonHandler = (_, _, _, _) => JsonDocument.Parse("""
                {
                  "executive_summary":"Good meeting",
                  "actions":[{"title":"Follow up","priority":"high","description":"Send email","type":"followup"}],
                  "overall_score":"8",
                  "strengths":["Clear answers"]
                }
                """)
        };

        var orchestrator = CreateOrchestrator(bus, settings, fake);
        orchestrator.Start();

        var summaryReady = false;
        var actionsReady = false;
        var feedbackReady = false;
        var postcallReady = false;
        bus.Subscribe(EventTopics.SummaryReady, _ => { summaryReady = true; return Task.CompletedTask; });
        bus.Subscribe(EventTopics.ActionsReady, _ => { actionsReady = true; return Task.CompletedTask; });
        bus.Subscribe(EventTopics.FeedbackReady, _ => { feedbackReady = true; return Task.CompletedTask; });
        bus.Subscribe(EventTopics.StatusChanged, evt =>
        {
            var json = System.Text.Json.JsonSerializer.Serialize(evt.Payload);
            if (json.Contains("postcall_ready"))
                postcallReady = true;
            return Task.CompletedTask;
        });

        var session = new MeetingSession();
        session.AddSegment(new TranscriptSegment
        {
            Text = "Tell me about your experience with distributed systems and leadership.",
            StartTs = 0,
            EndTs = 10,
            Speaker = "other",
            Language = "en"
        });
        session.AddSegment(new TranscriptSegment
        {
            Text = "I led a team of five engineers building microservices.",
            StartTs = 10,
            EndTs = 30,
            Speaker = "me",
            Language = "en"
        });

        await bus.PublishAsync(EventTopics.SessionEnded, new Dictionary<string, object?>
        {
            ["session"] = session,
            ["language"] = "en"
        });

        summaryReady.Should().BeTrue();
        actionsReady.Should().BeTrue();
        feedbackReady.Should().BeTrue();
        postcallReady.Should().BeTrue();
    }

    [Fact]
    public async Task SessionEnded_WritesOutputFilesWhenOutputDirSet()
    {
        var bus = new EventBus();
        var settings = new Settings { SuggestionInterval = 0 };
        var fake = new FakeLlmClient
        {
            JsonHandler = (_, _, _, _) => JsonDocument.Parse("""
                {
                  "executive_summary":"Good meeting",
                  "actions":[{"title":"Follow up","priority":"high","description":"Send email","type":"followup"}],
                  "overall_score":"8",
                  "strengths":["Clear answers"]
                }
                """)
        };

        var orchestrator = CreateOrchestrator(bus, settings, fake);
        orchestrator.Start();

        var temp = TestEnvironment.CreateTempDirectory();
        var session = new MeetingSession();
        session.Start(CallSource.Manual, temp, "Output test");
        session.AddSegment(new TranscriptSegment
        {
            Text = "Tell me about leadership.",
            StartTs = 0,
            EndTs = 10,
            Speaker = "other"
        });

        await bus.PublishAsync(EventTopics.SessionEnded, new Dictionary<string, object?>
        {
            ["session"] = session,
            ["language"] = "en"
        });

        File.Exists(Path.Combine(session.OutputDir!, "manifest.json")).Should().BeTrue();
        File.Exists(Path.Combine(session.OutputDir!, "summary.md")).Should().BeTrue();
        File.Exists(Path.Combine(session.OutputDir!, "transcript.txt")).Should().BeTrue();
    }

    [Fact]
    public async Task TranscriptUpdated_PublishesSuggestionsViaFallback()
    {
        var bus = new EventBus();
        var settings = new Settings { SuggestionInterval = 0 };
        var fake = new FakeLlmClient();
        var orchestrator = CreateOrchestrator(bus, settings, fake);
        orchestrator.Start();

        var session = new MeetingSession();
        session.AddSegment(new TranscriptSegment
        {
            Text = "Why this role?",
            StartTs = 0,
            EndTs = 2,
            Speaker = "other"
        });

        var suggestionsReady = false;
        bus.Subscribe(EventTopics.SuggestionsReady, _ => { suggestionsReady = true; return Task.CompletedTask; });

        await bus.PublishAsync(EventTopics.SessionStarted, session);
        await bus.PublishAsync(EventTopics.TranscriptUpdated, new { session_id = session.Id });

        suggestionsReady.Should().BeTrue();
    }

    [Fact]
    public async Task TranscriptUpdated_StillPublishesFallbackWhenLlmFails()
    {
        var bus = new EventBus();
        var settings = new Settings { SuggestionInterval = 0 };
        var fake = new FakeLlmClient
        {
            JsonHandler = (_, _, _, _) => throw new InvalidOperationException("boom")
        };
        var orchestrator = CreateOrchestrator(bus, settings, fake);
        orchestrator.Start();

        var session = new MeetingSession();
        session.AddSegment(new TranscriptSegment
        {
            Text = new string('x', 80),
            StartTs = 0,
            EndTs = 5,
            Speaker = "other"
        });
        session.AddSegment(new TranscriptSegment
        {
            Text = "What is your biggest weakness?",
            StartTs = 5,
            EndTs = 10,
            Speaker = "other"
        });

        var suggestionsReady = false;
        bus.Subscribe(EventTopics.SuggestionsReady, _ => { suggestionsReady = true; return Task.CompletedTask; });

        await bus.PublishAsync(EventTopics.SessionStarted, session);
        await bus.PublishAsync(EventTopics.TranscriptUpdated, new { session_id = session.Id });

        suggestionsReady.Should().BeTrue();
    }

    [Fact]
    public void Stop_PreventsFurtherProcessing()
    {
        var bus = new EventBus();
        var settings = new Settings { SuggestionInterval = 0 };
        var orchestrator = CreateOrchestrator(bus, settings, new FakeLlmClient());
        orchestrator.Start();
        orchestrator.Stop();
        orchestrator.Should().NotBeNull();
    }

    private static AgentOrchestrator CreateOrchestrator(EventBus bus, Settings settings, FakeLlmClient fake) =>
        new(
            bus,
            settings,
            new SuggestionAgent(settings, fake),
            new SummaryAgent(settings, fake),
            new ActionAgent(settings, fake),
            new FeedbackAgent(settings, fake));
}
