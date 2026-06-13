using System.Text.Json;
using Coach.Core.Engagement;
using FluentAssertions;

namespace Coach.Core.Tests;

public class EngagementMetricsTests
{
    [Theory]
    [InlineData("2025-06-10_14-30_teams", "2025-06-10")]
    [InlineData("invalid", null)]
    public void SessionFolderDate_ParsesDirectoryNames(string dirName, string? expected)
    {
        var result = EngagementMetrics.SessionFolderDate(dirName);
        if (expected is null)
            result.Should().BeNull();
        else
            result.Should().Be(DateOnly.Parse(expected));
    }

    [Theory]
    [InlineData("done", "done")]
    [InlineData("completed", "done")]
    [InlineData("inprogress", "in_progress")]
    [InlineData("todo", "todo")]
    public void NormalizeActionStatus_Works(string status, string expected)
    {
        var action = new Dictionary<string, JsonElement>
        {
            ["status"] = JsonSerializer.SerializeToElement(status)
        };
        EngagementMetrics.NormalizeActionStatus(action).Should().Be(expected);
    }

    [Fact]
    public void StreakDays_CountsConsecutiveActivity()
    {
        var today = new DateOnly(2025, 6, 12);
        var dates = new HashSet<DateOnly>
        {
            today,
            today.AddDays(-1),
            today.AddDays(-2)
        };
        EngagementMetrics.StreakDays(dates, today).Should().Be(3);
    }

    [Fact]
    public void StreakDays_AllowsYesterdayWhenNoActivityToday()
    {
        var today = new DateOnly(2025, 6, 12);
        var dates = new HashSet<DateOnly> { today.AddDays(-1) };
        EngagementMetrics.StreakDays(dates, today).Should().Be(1);
    }

    [Fact]
    public void ComputeEngagementSnapshot_AggregatesSessions()
    {
        var temp = CreateSessionTree();
        var today = new DateOnly(2025, 6, 12);
        var snapshot = EngagementMetrics.ComputeEngagementSnapshot(temp, weeklyGoal: 3, today: today);

        snapshot.SessionsThisWeek.Should().BeGreaterThan(0);
        snapshot.Streak.Should().BeGreaterThan(0);
        snapshot.PrimaryFocus.Should().NotBeNullOrWhiteSpace();
        snapshot.RecentScores.Should().NotBeEmpty();
    }

    [Fact]
    public void BuildWeeklyDigestMarkdown_IncludesSessionsAndReflection()
    {
        var temp = CreateSessionTree();
        var today = new DateOnly(2025, 6, 12);
        var snapshot = EngagementMetrics.ComputeEngagementSnapshot(temp, today: today);
        var markdown = EngagementMetrics.BuildWeeklyDigestMarkdown(snapshot, temp, today);

        markdown.Should().Contain("# Weekly coaching digest");
        markdown.Should().Contain("## Sessions this week");
        markdown.Should().Contain("Self-reflection notes");
    }

    [Fact]
    public void ExtractFocusThemes_ReturnsPrimaryAndSecondary()
    {
        var sessions = EngagementMetrics.IterateParsedSessions(CreateSessionTree()).ToList();
        var (primary, secondary) = EngagementMetrics.ExtractFocusThemes(sessions);
        primary.Should().NotBeNull();
        secondary.Should().NotBeNull();
    }

    [Fact]
    public void IterateParsedSessions_LoadsManifestAndTasksFallback()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        var sessionDir = Path.Combine(temp, "2025-06-11_10-00_manual");
        Directory.CreateDirectory(sessionDir);
        File.WriteAllText(Path.Combine(sessionDir, "summary.md"),
            "# Summary\n\n**Overall Score:** 8.5/10\n");
        File.WriteAllText(Path.Combine(sessionDir, "tasks.json"),
            JsonSerializer.Serialize(new { actions = new[] { new { title = "Follow up", status = "todo" } } }));

        var sessions = EngagementMetrics.IterateParsedSessions(temp).ToList();
        sessions.Should().HaveCount(1);
        sessions[0].OverallScore.Should().Be(8.5);
        sessions[0].Actions.Should().HaveCount(1);
    }

    private static string CreateSessionTree()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        WriteSession(temp, "2025-06-12_09-00_teams", practice: false, score: 8.0);
        WriteSession(temp, "2025-06-11_15-30_practice", practice: true, score: 7.0);
        WriteSession(temp, "2025-06-05_12-00_meet", practice: false, score: 6.5);
        return temp;
    }

    private static void WriteSession(string root, string folder, bool practice, double score)
    {
        var dir = Path.Combine(root, folder);
        Directory.CreateDirectory(dir);
        var manifest = new
        {
            name = folder,
            session_metadata = new
            {
                source = practice ? "practice" : "teams",
                engagement = new
                {
                    reflection = new
                    {
                        went_better = "Used STAR",
                        change_next = "Be more specific"
                    }
                }
            },
            summary = new { },
            actions = new object[]
            {
                new Dictionary<string, object?>
                {
                    ["title"] = "Practice STAR",
                    ["status"] = "todo",
                    ["due_date"] = "2025-06-01"
                },
                new Dictionary<string, object?>
                {
                    ["title"] = "Send thank you",
                    ["status"] = "done",
                    ["completed_at"] = "2025-06-12T10:00:00Z"
                }
            },
            feedback = new
            {
                overall_score = score,
                improvements = new[] { "Need more specific examples and clarity" }
            }
        };

        File.WriteAllText(Path.Combine(dir, "manifest.json"), JsonSerializer.Serialize(manifest));
        if (practice)
            File.WriteAllText(Path.Combine(dir, "qa_pairs.json"), "[]");
    }
}

public class EngagementStoreTests
{
    [Fact]
    public void SaveManifestActionsAndMetadata_UpdatesManifestAndTasks()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        var manifestPath = Path.Combine(temp, "manifest.json");
        File.WriteAllText(manifestPath, JsonSerializer.Serialize(new
        {
            session_metadata = new { source = "teams", engagement = new { note = "old" } },
            actions = Array.Empty<object>()
        }));
        File.WriteAllText(Path.Combine(temp, "tasks.json"), JsonSerializer.Serialize(new { actions = Array.Empty<object>() }));

        var store = new EngagementStore();
        var actions = new List<Dictionary<string, object?>>
        {
            new() { ["title"] = "Updated", ["status"] = "todo" }
        };
        var ok = store.SaveManifestActionsAndMetadata(temp, actions, new Dictionary<string, object?>
        {
            ["engagement"] = new Dictionary<string, object?> { ["reflection"] = new { went_better = "yes" } }
        });

        ok.Should().BeTrue();
        var manifest = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(File.ReadAllText(manifestPath))!;
        manifest["actions"].GetArrayLength().Should().Be(1);
        manifest["generated_at"].GetString().Should().NotBeNullOrWhiteSpace();

        var tasks = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(File.ReadAllText(Path.Combine(temp, "tasks.json")))!;
        tasks["action_count"].GetInt32().Should().Be(1);
    }

    [Fact]
    public void SaveManifestActionsAndMetadata_ReturnsFalseWhenMissingManifest()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        new EngagementStore().SaveManifestActionsAndMetadata(temp, Array.Empty<Dictionary<string, object?>>())
            .Should().BeFalse();
    }
}
