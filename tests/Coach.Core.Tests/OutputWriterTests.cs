using Coach.Core.Outputs;
using FluentAssertions;
using Moq;

namespace Coach.Core.Tests;

public class OutputWriterTests
{
    [Fact]
    public async Task MarkdownWriter_WritesSummaryTasksAndTranscript()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        var writer = new MarkdownWriter();
        var summary = new Dictionary<string, object?>
        {
            ["meeting_type"] = "interview",
            ["executive_summary"] = "Strong performance",
            ["key_points"] = new[] { "Point A", "Point B" },
            ["notable_moments"] = new[]
            {
                new Dictionary<string, object?>
                {
                    ["moment"] = "00:30",
                    ["what"] = "Asked about leadership",
                    ["significance"] = "Core competency"
                }
            }
        };
        var actions = new List<Dictionary<string, object?>>
        {
            new()
            {
                ["title"] = "Follow up",
                ["priority"] = "high",
                ["due_date"] = "2025-06-15",
                ["owner"] = "Me",
                ["description"] = "Send email"
            }
        };
        var feedback = new Dictionary<string, object?>
        {
            ["overall_score"] = 8,
            ["strengths"] = new[] { "Clear answers" },
            ["improvements"] = new[] { "Add metrics" },
            ["improvement_examples"] = new[]
            {
                new Dictionary<string, object?>
                {
                    ["timestamp"] = "01:00",
                    ["topic"] = "Metrics",
                    ["quote_from_call"] = "I improved things",
                    ["issue"] = "Vague",
                    ["better_example"] = "Increased revenue 12%"
                }
            }
        };

        await writer.WriteAsync(temp, summary, actions, feedback, "[00:01] [Me] Hello");

        File.ReadAllText(Path.Combine(temp, "summary.md")).Should().Contain("Strong performance");
        File.ReadAllText(Path.Combine(temp, "tasks.md")).Should().Contain("Follow up");
        File.ReadAllText(Path.Combine(temp, "transcript.txt")).Should().Contain("Hello");
    }

    [Fact]
    public async Task JsonWriter_WritesTasksAndManifest()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        var existingManifest = Path.Combine(temp, "manifest.json");
        File.WriteAllText(existingManifest,
            """{"name":"Old","session_metadata":{"live_tips":["tip"]}}""");

        var writer = new JsonWriter();
        var actions = new List<Dictionary<string, object?>>
        {
            new() { ["title"] = "Task 1", ["priority"] = "medium" }
        };
        var summary = new Dictionary<string, object?> { ["meeting_type"] = "interview" };
        var feedback = new Dictionary<string, object?> { ["overall_score"] = 7 };

        await writer.WriteAsync(temp, actions, summary, feedback, new Dictionary<string, object?>());

        File.Exists(Path.Combine(temp, "tasks.json")).Should().BeTrue();
        File.ReadAllText(existingManifest).Should().Contain("Task 1");
        File.ReadAllText(existingManifest).Should().Contain("live_tips");
    }

    [Fact]
    public async Task ICalWriter_WritesEventsForDueDates()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        var writer = new ICalWriter();
        var actions = new List<Dictionary<string, object?>>
        {
            new()
            {
                ["title"] = "Due task",
                ["due_date"] = "2025-06-20",
                ["priority"] = "high",
                ["description"] = "Details",
                ["reference_from_meeting"] = "Let's follow up"
            }
        };

        var path = await writer.WriteAsync(temp, actions, new Dictionary<string, object?> { ["source"] = "teams" });
        path.Should().NotBeNull();
        var ics = File.ReadAllText(path!);
        ics.Should().Contain("BEGIN:VCALENDAR");
        ics.Should().Contain("Due task");
        ics.Should().Contain("20250620");
    }

    [Fact]
    public async Task ICalWriter_WritesFallbackEventWithoutDueDates()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        var path = await new ICalWriter().WriteAsync(
            temp,
            new List<Dictionary<string, object?>> { new() { ["title"] = "No due" } },
            new Dictionary<string, object?> { ["source"] = "meet" });

        File.ReadAllText(path!).Should().Contain("Meeting Actions (Meet)");
    }

    [Fact]
    public async Task NotionWriter_SkipsWithoutToken()
    {
        var result = await new NotionWriter("").ExportAsync();
        result.SummaryPage.Should().BeNull();
        result.ActionsCreated.Should().Be(0);
    }

    [Fact]
    public async Task NotionWriter_ExportsSummaryAndActions()
    {
        var notion = new Mock<INotionClient>();
        notion.Setup(c => c.CreatePageAsync(It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<IReadOnlyList<Dictionary<string, object?>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new NotionPageResult("https://notion.so/page", "page-id"));
        notion.Setup(c => c.RetrieveDatabaseAsync("db", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new NotionDatabaseResult(new Dictionary<string, NotionPropertyInfo>
            {
                ["Name"] = new("Name", "title", Array.Empty<string>()),
                ["Status"] = new("Status", "status", new[] { "Not started", "Done" }),
                ["Priority"] = new("Priority", "select", new[] { "High", "Medium" })
            }));
        notion.Setup(c => c.CreateDatabasePageAsync("db", It.IsAny<IReadOnlyDictionary<string, object?>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new NotionPageResult("https://notion.so/task", "task-id"));

        var writer = new NotionWriter("token", notion.Object);
        var result = await writer.ExportAsync(
            summary: new Dictionary<string, object?>
            {
                ["executive_summary"] = "Good call",
                ["key_points"] = new[] { "A", "B" }
            },
            actions: new List<Dictionary<string, object?>>
            {
                new() { ["title"] = "Task", ["priority"] = "high" }
            },
            sessionMetadata: new Dictionary<string, object?> { ["source"] = "teams", ["started_at"] = "2025-06-12T10:00:00Z" },
            parentPageId: "parent",
            databaseId: "db");

        result.SummaryPage.Should().Be("https://notion.so/page");
        result.ActionsCreated.Should().Be(1);
    }

    [Theory]
    [InlineData("status", new[] { "Not started" }, "Not started")]
    [InlineData("select", new[] { "Todo" }, "Todo")]
    public void NotionWriter_ResolveStatusName_Works(string type, string[] options, string expected)
    {
        var props = new Dictionary<string, NotionPropertyInfo>
        {
            ["Status"] = new("Status", type, options)
        };
        NotionWriter.ResolveStatusName(props).Should().Be(expected);
    }
}
