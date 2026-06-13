using System.Text.Json;
using Coach.Core;
using Coach.Core.Config;
using Coach.Core.Core;
using Coach.Core.Engagement;
using Coach.Core.Outputs;
using FluentAssertions;
using Moq;

namespace Coach.Core.Tests;

public class AdditionalCoverageTests : IDisposable
{
    private readonly Dictionary<string, string?> _originalEnv = new();

    public void Dispose()
    {
        foreach (var (key, value) in _originalEnv)
            Environment.SetEnvironmentVariable(key, value);
    }

    private void SetEnv(string key, string? value)
    {
        if (!_originalEnv.ContainsKey(key))
            _originalEnv[key] = Environment.GetEnvironmentVariable(key);
        Environment.SetEnvironmentVariable(key, value);
    }

    [Fact]
    public void Settings_BindFromConfiguration_ParsesNumericFields()
    {
        SetEnv("MLX_EMBED_MAX_LENGTH", "128");
        SetEnv("TRANSCRIPTION_SEGMENT_DURATION", "2.5");
        SetEnv("SILENCE_THRESHOLD", "0.01");
        SetEnv("SPEAKER_SWAP", "true");

        var settings = Settings.Load(repoRoot: TestEnvironment.CreateTempDirectory());
        settings.MlxEmbedMaxLength.Should().Be(128);
        settings.TranscriptionSegmentDuration.Should().Be(2.5);
        settings.SilenceThreshold.Should().Be(0.01);
        settings.SpeakerSwap.Should().BeTrue();
    }

    [Fact]
    public void Settings_WriteEnvFile_PreservesComments()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        var envPath = Path.Combine(temp, ".env");
        File.WriteAllText(envPath, "# comment\nKEEP=1\n");

        Settings.WriteEnvFile(new Dictionary<string, string> { ["NEW_KEY"] = "value" }, envPath);
        File.ReadAllText(envPath).Should().Contain("# comment").And.Contain("NEW_KEY=value");
    }

    [Fact]
    public async Task NotionWriter_ExportsActionsWithDatabaseFailures()
    {
        var notion = new Mock<INotionClient>();
        notion.Setup(c => c.RetrieveDatabaseAsync("db", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new NotionDatabaseResult(new Dictionary<string, NotionPropertyInfo>
            {
                ["Title"] = new("Title", "title", Array.Empty<string>()),
                ["Status"] = new("Status", "select", new[] { "Todo" })
            }));
        notion.Setup(c => c.CreateDatabasePageAsync("db", It.IsAny<IReadOnlyDictionary<string, object?>>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("rate limited"));

        var result = await new NotionWriter("token", notion.Object).ExportAsync(
            actions: new List<Dictionary<string, object?>> { new() { ["title"] = "A" } },
            databaseId: "db");

        result.ActionsCreated.Should().Be(0);
        result.ActionsSkipped.Should().Be(1);
    }

    [Fact]
    public void NotionWriter_ResolveStatusSelectBranch()
    {
        var props = new Dictionary<string, NotionPropertyInfo>
        {
            ["Status"] = new("Status", "select", new[] { "Backlog" })
        };
        NotionWriter.ResolveStatusName(props).Should().Be("Backlog");
    }

    [Fact]
    public void ICalWriter_WritesAllPriorityLevelsAndOwner()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        var path = ICalWriter.WriteIcs(temp,
            new List<Dictionary<string, object?>>
            {
                new() { ["title"] = "High", ["due_date"] = "2025-07-01", ["priority"] = "high", ["owner"] = "Coach" },
                new() { ["title"] = "Med", ["due_date"] = "2025-07-02", ["priority"] = "medium" },
                new() { ["title"] = "Low", ["due_date"] = "2025-07-03", ["priority"] = "low" }
            },
            new Dictionary<string, object?> { ["source"] = "teams" });

        var ics = File.ReadAllText(path!);
        ics.Should().Contain("ORGANIZER:Coach");
        ics.Should().Contain("PRIORITY:1");
        ics.Should().Contain("PRIORITY:5");
        ics.Should().Contain("PRIORITY:9");
    }

    [Fact]
    public void EngagementMetrics_NormalizeActionStatus_NullAction_ReturnsTodo()
    {
        EngagementMetrics.NormalizeActionStatus(null).Should().Be("todo");
    }

    [Fact]
    public void EngagementMetrics_CurrentWeekBounds_ReturnsMondayToSunday()
    {
        var (start, end) = EngagementMetrics.CurrentWeekBounds(new DateOnly(2025, 6, 12));
        start.DayOfWeek.Should().Be(DayOfWeek.Monday);
        end.DayOfWeek.Should().Be(DayOfWeek.Sunday);
        (end.DayNumber - start.DayNumber).Should().Be(6);
    }

    [Fact]
    public void EngagementMetrics_LoadSessionFromDir_InvalidDate_ReturnsNull()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        var bad = Path.Combine(temp, "2025-99-99_10-00_teams");
        Directory.CreateDirectory(bad);
        EngagementMetrics.IterateParsedSessions(temp).Should().BeEmpty();
    }

    [Fact]
    public void EngagementMetrics_BuildDigest_WithoutScoresOrFocus()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        var snapshot = new EngagementSnapshot { WeeklyGoal = 3 };
        var md = EngagementMetrics.BuildWeeklyDigestMarkdown(snapshot, temp, new DateOnly(2025, 6, 12));
        md.Should().Contain("No sessions in this week");
    }

    [Fact]
    public async Task EventBus_RunningDispatchLoop_ProcessesMultipleEvents()
    {
        await using var bus = new EventBus();
        var hits = 0;
        bus.Subscribe(EventTopics.DocumentIngested, _ =>
        {
            Interlocked.Increment(ref hits);
            return Task.CompletedTask;
        });

        using var cts = new CancellationTokenSource();
        var loop = bus.DispatchLoopAsync(cts.Token);
        await bus.PublishAsync(EventTopics.DocumentIngested);
        await bus.PublishAsync(EventTopics.DocumentIngested);
        await Task.Delay(100);
        cts.Cancel();
        bus.Stop();
        try { await loop; } catch (OperationCanceledException) { }
        hits.Should().Be(2);
    }

    [Fact]
    public void MeetingSession_StartWithoutTitle_UsesSourceOnly()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        var session = new MeetingSession();
        session.Start(CallSource.Teams, temp);
        Path.GetFileName(session.OutputDir).Should().EndWith("_teams");
    }

    [Fact]
    public void SingleInstanceLock_ReleaseAllowsReacquire()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        SingleInstanceLock.TryAcquire(temp, out var first).Should().BeTrue();
        first!.Dispose();
        SingleInstanceLock.TryAcquire(temp, out var second).Should().BeTrue();
        second!.Dispose();
    }

    [Fact]
    public void JsonWriter_PreservesExistingNameWhenMetadataEmpty()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        File.WriteAllText(Path.Combine(temp, "manifest.json"), """{"name":"Persisted Name"}""");
        JsonWriter.Write(temp, Array.Empty<Dictionary<string, object?>>(),
            new Dictionary<string, object?>(), null, new Dictionary<string, object?>());
        File.ReadAllText(Path.Combine(temp, "manifest.json")).Should().Contain("Persisted Name");
    }

    [Fact]
    public async Task SessionManager_EndSession_NoOpWhenNoSession()
    {
        var settings = new Settings { SessionsDir = TestEnvironment.CreateTempDirectory() };
        settings.Normalize();
        var manager = new SessionManager(new EventBus(), settings);
        await manager.EndSessionAsync();
        manager.CurrentSession.Should().BeNull();
    }
}
