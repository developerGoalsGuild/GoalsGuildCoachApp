using Coach.Core.Engagement;
using Coach.Core.History;
using Coach.Core.Outputs;
using FluentAssertions;

namespace Coach.Core.Tests;

public class SessionHistoryLoaderTests
{
    [Fact]
    public void LoadAll_ReadsManifestAndFilters()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        var sessionDir = Path.Combine(temp, "2025-06-12_14-30_manual_acme");
        Directory.CreateDirectory(sessionDir);
        File.WriteAllText(Path.Combine(sessionDir, "manifest.json"),
            """
            {
              "name": "Acme interview",
              "summary": { "language": "en" },
              "actions": [
                { "title": "Follow up", "priority": "high", "due_date": "2020-01-01", "status": "todo" }
              ],
              "feedback": { "overall_score": 8 }
            }
            """);

        var all = SessionHistoryLoader.LoadAll(temp, new DateOnly(2025, 6, 12));
        all.Should().HaveCount(1);
        all[0].Name.Should().Be("Acme interview");
        all[0].Score.Should().Be("8/10");
        all[0].HasOverdueActions.Should().BeTrue();

        SessionHistoryLoader.Filter(all, "overdue").Should().HaveCount(1);
        SessionHistoryLoader.Filter(all, "practice").Should().BeEmpty();
    }
}

public class SessionOutputWriterTests
{
    [Fact]
    public async Task WriteAsync_WritesManifestSummaryAndTranscript()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        var writer = new SessionOutputWriter(new Coach.Core.Config.Settings());
        var summary = new Dictionary<string, object?>
        {
            ["executive_summary"] = "Strong interview",
            ["meeting_type"] = "interview"
        };
        var actions = new List<Dictionary<string, object?>>
        {
            new() { ["title"] = "Send thank-you", ["priority"] = "high" }
        };
        var feedback = new Dictionary<string, object?> { ["overall_score"] = 9 };
        var metadata = new Dictionary<string, object?> { ["source"] = "manual", ["name"] = "Test" };

        await writer.WriteAsync(temp, summary, actions, feedback, metadata, "[00:01] [Me] Hello");

        File.Exists(Path.Combine(temp, "manifest.json")).Should().BeTrue();
        File.Exists(Path.Combine(temp, "summary.md")).Should().BeTrue();
        File.Exists(Path.Combine(temp, "transcript.txt")).Should().BeTrue();
        File.ReadAllText(Path.Combine(temp, "manifest.json")).Should().Contain("Send thank-you");
    }
}
