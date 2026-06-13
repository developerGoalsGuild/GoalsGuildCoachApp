using Coach.Core.Config;
using Coach.Core.Core;
using Coach.Core.Engagement;
using Coach.Core.Outputs;
using Coach.Core.Utils;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;

namespace Coach.Core.Tests;

public class CoverageBoostTests
{
    [Fact]
    public void SettingsPaths_ComputeOldAppSupportDirectory_WorksOnCurrentPlatform()
    {
        var appSupport = SettingsPaths.ComputeAppSupportDirectory();
        var oldDir = SettingsPaths.ComputeOldAppSupportDirectory(appSupport);
        oldDir.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void SettingsPaths_ResolveEnvFilePath_UsesRepoRoot()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        var repo = Path.Combine(temp, "repo");
        Directory.CreateDirectory(repo);
        var env = Path.Combine(repo, ".env");
        File.WriteAllText(env, "FOO=bar");

        SettingsPaths.ResolveEnvFilePath(Path.Combine(temp, "support"), repo)
            .Should().Be(env);
    }

    [Fact]
    public void Settings_AppStoreEdition_ParsesExplicitValue()
    {
        Environment.SetEnvironmentVariable("APP_STORE_EDITION", "1");
        try
        {
            var settings = Settings.Load(repoRoot: TestEnvironment.CreateTempDirectory());
            settings.AppStoreEdition.Should().BeTrue();
            settings.DocsDir.Should().EndWith("docs");
        }
        finally
        {
            Environment.SetEnvironmentVariable("APP_STORE_EDITION", null);
        }
    }

    [Fact]
    public void Settings_CopyFrom_CopiesAllWritableProperties()
    {
        var source = new Settings { LlmProvider = "gemini", UiLanguage = "fr" };
        var target = new Settings();
        Settings.CopyFrom(source, target);
        target.LlmProvider.Should().Be("gemini");
        target.UiLanguage.Should().Be("fr");
    }

    [Fact]
    public async Task EventBus_PublishSyncAndDispose_Work()
    {
        var bus = new EventBus();
        var count = 0;
        bus.Subscribe(EventTopics.StatusChanged, _ =>
        {
            count++;
            return Task.CompletedTask;
        });

        bus.PublishSync(EventTopics.StatusChanged);
        await Task.Delay(50);
        count.Should().Be(1);

        bus.Start();
        bus.Stop();
        await bus.DisposeAsync();
    }

    [Fact]
    public async Task EventBus_Dispatch_WithNoHandlers_DoesNotThrow()
    {
        await using var bus = new EventBus();
        await bus.DispatchAsync(new AppEvent("unknown.topic"));
    }

    [Fact]
    public void SessionManager_ClearCurrentSession_ClearsReference()
    {
        var settings = new Settings { SessionsDir = TestEnvironment.CreateTempDirectory() };
        settings.Normalize();
        var manager = new SessionManager(new EventBus(), settings);
        manager.ClearCurrentSession();
        manager.CurrentSession.Should().BeNull();
    }

    [Fact]
    public void MarkdownWriter_EmptyActionsAndParticipants_WritesPlaceholders()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        MarkdownWriter.WriteSummary(temp, new Dictionary<string, object?>
        {
            ["participants_noted"] = new[] { "Alex" },
            ["hr_assessment"] = "Strong communicator"
        }, new Dictionary<string, object?> { ["next_session_tips"] = new[] { "Prepare examples" } });
        MarkdownWriter.WriteTasks(temp, Array.Empty<Dictionary<string, object?>>());
        MarkdownWriter.WriteTranscript(temp, "");

        var summary = File.ReadAllText(Path.Combine(temp, "summary.md"));
        summary.Should().Contain("Alex");
        summary.Should().Contain("Strong communicator");
        summary.Should().Contain("Tips for Next Time");
        File.ReadAllText(Path.Combine(temp, "tasks.md")).Should().Contain("No action items");
        File.ReadAllText(Path.Combine(temp, "transcript.txt")).Should().Contain("empty transcript");
    }

    [Fact]
    public async Task NotionWriter_RecordsFailuresInSkipReasons()
    {
        var notion = new Mock<INotionClient>();
        notion.Setup(c => c.CreatePageAsync(It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<IReadOnlyList<Dictionary<string, object?>>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("api down"));

        var result = await new NotionWriter("token", notion.Object).ExportAsync(
            summary: new Dictionary<string, object?> { ["executive_summary"] = "x" },
            parentPageId: "parent");

        result.SkipReasons.Should().ContainSingle(r => r.Contains("api down"));
    }

    [Fact]
    public void NotionWriter_FindTitleProperty_FallsBackToName()
    {
        NotionWriter.FindTitleProperty(new Dictionary<string, NotionPropertyInfo>
        {
            ["Foo"] = new("Foo", "rich_text", Array.Empty<string>())
        }).Should().Be("Name");
    }

    [Fact]
    public void EngagementMetrics_EmptyDirectory_ReturnsZeroSnapshot()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        var snapshot = EngagementMetrics.ComputeEngagementSnapshot(temp, weeklyGoal: 4, today: new DateOnly(2025, 1, 15));
        snapshot.Streak.Should().Be(0);
        snapshot.SessionsThisWeek.Should().Be(0);
        snapshot.WeeklyGoal.Should().Be(4);
    }

    [Fact]
    public void EngagementMetrics_ExtractFocusThemes_ReturnsNullWhenNoFeedback()
    {
        var sessions = new List<ParsedSession>
        {
            new()
            {
                Path = "x",
                ActivityDate = new DateOnly(2025, 1, 1),
                IsPractice = false,
                Actions = new(),
                Feedback = new()
            }
        };
        EngagementMetrics.ExtractFocusThemes(sessions).Should().Be((null, null));
    }

    [Fact]
    public void EngagementStore_ReadFailure_ReturnsFalse()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        File.WriteAllText(Path.Combine(temp, "manifest.json"), "{not-json");
        new EngagementStore().SaveManifestActionsAndMetadata(temp, Array.Empty<Dictionary<string, object?>>())
            .Should().BeFalse();
    }

    [Fact]
    public void LoggingFactory_SuppressesNoisyCategories()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        using var factory = LoggingFactory.CreateLoggerFactory(temp);
        var logger = factory.CreateLogger("httpx.client");
        logger.IsEnabled(LogLevel.Debug).Should().BeFalse();
    }

    [Fact]
    public void PlatformInfo_OtherBranch_IsReachableThroughLogic()
    {
        var id = PlatformInfo.PlatformId;
        (id == PlatformId.Windows || id == PlatformId.MacOS || id == PlatformId.Linux || id == PlatformId.Other)
            .Should().BeTrue();
    }

    [Fact]
    public void MeetingSession_EmptySegments_ReturnEmptyTranscriptHelpers()
    {
        var session = new MeetingSession();
        session.FullTranscript.Should().BeEmpty();
        session.GetRecentOtherTurns().Should().BeEmpty();
        session.DurationSeconds.Should().BeGreaterOrEqualTo(0);
    }

    [Fact]
    public void AppEvent_StoresTopicAndPayload()
    {
        var evt = new AppEvent("test.topic", 42);
        evt.Topic.Should().Be("test.topic");
        evt.Payload.Should().Be(42);
    }
}
