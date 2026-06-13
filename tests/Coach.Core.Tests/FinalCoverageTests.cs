using Coach.Core.Config;
using Coach.Core.Core;
using Coach.Core.Engagement;
using Coach.Core.Outputs;
using Coach.Core.Utils;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;

namespace Coach.Core.Tests;

public class FinalCoverageTests
{
    [Fact]
    public void LoggingFactory_WritesMultipleLevels()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        using var factory = LoggingFactory.CreateLoggerFactory(temp, LogLevel.Debug);
        var logger = factory.CreateLogger("Coach.Core.Final");
        logger.LogDebug("debug");
        logger.LogWarning("warn");
        factory.Dispose();
    }

    [Fact]
    public void SettingsProvider_ExposesSupportDirs()
    {
        SettingsProvider.ResetForTests();
        SettingsProvider.AppSupportDir.Should().Be(SettingsPaths.ComputeAppSupportDirectory());
        SettingsProvider.OldAppSupportDir.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void Settings_RefreshRuntimeSettings_MutatesTarget()
    {
        SettingsProvider.ResetForTests();
        var target = SettingsProvider.GetSettings(repoRoot: TestEnvironment.CreateTempDirectory());
        var before = target.UiLanguage;
        Environment.SetEnvironmentVariable("UI_LANGUAGE", before == "en" ? "pt" : "en");
        try
        {
            Settings.RefreshRuntimeSettings(target, repoRoot: TestEnvironment.CreateTempDirectory());
            target.UiLanguage.Should().NotBe(before);
        }
        finally
        {
            Environment.SetEnvironmentVariable("UI_LANGUAGE", null);
        }
    }

    [Fact]
    public void MarkdownWriter_CoversMediumLowPriorityAndScoreBreakdown()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        MarkdownWriter.WriteSummary(temp,
            new Dictionary<string, object?>(),
            new Dictionary<string, object?>
            {
                ["overall_score"] = 9,
                ["score_breakdown"] = new Dictionary<string, object?> { ["clarity"] = 8, ["structure"] = 9 },
                ["strengths"] = new[] { "Clear" },
                ["improvements"] = new[] { "More metrics" }
            });
        MarkdownWriter.WriteTasks(temp, new List<Dictionary<string, object?>>
        {
            new() { ["title"] = "Med", ["priority"] = "medium" },
            new() { ["title"] = "Low", ["priority"] = "low", ["reference_from_meeting"] = "quote", ["timestamp"] = "01:00" }
        });

        var tasks = File.ReadAllText(Path.Combine(temp, "tasks.md"));
        tasks.Should().Contain("Medium Priority");
        tasks.Should().Contain("Low Priority");
        File.ReadAllText(Path.Combine(temp, "summary.md")).Should().Contain("Score breakdown");
    }

    [Fact]
    public void EngagementStore_TasksSyncFailure_StillReturnsTrue()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        File.WriteAllText(Path.Combine(temp, "manifest.json"), "{}");
        File.WriteAllText(Path.Combine(temp, "tasks.json"), "not-json");
        new EngagementStore().SaveManifestActionsAndMetadata(temp,
            new List<Dictionary<string, object?>> { new() { ["title"] = "x" } }).Should().BeTrue();
    }

    [Fact]
    public void EngagementMetrics_ManifestParseFailure_StillLoadsDate()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        var dir = Path.Combine(temp, "2025-06-01_09-00_teams");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "manifest.json"), "{bad");
        EngagementMetrics.IterateParsedSessions(temp).Should().HaveCount(1);
    }

    [Fact]
    public void MeetingSession_Slugify_TruncatesLongTitles()
    {
        var longTitle = new string('A', 80);
        MeetingSession.SlugifyTitle(longTitle).Length.Should().BeLessOrEqualTo(48);
    }

    [Fact]
    public async Task NotionWriter_ExportSummaryOnly_WithMinimalSummary()
    {
        var notion = new Mock<INotionClient>();
        notion.Setup(n => n.CreatePageAsync(It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<IReadOnlyList<Dictionary<string, object?>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new NotionPageResult("url", "id"));

        var result = await new NotionWriter("token", notion.Object).ExportAsync(
            summary: new Dictionary<string, object?>(),
            actions: new List<Dictionary<string, object?>>(),
            parentPageId: "p");
        result.SummaryPage.Should().Be("url");
    }

    [Fact]
    public void PlatformInfo_ReportsCurrentPlatform()
    {
        if (OperatingSystem.IsMacOS())
            Coach.Core.Utils.PlatformInfo.PlatformId.Should().Be(Coach.Core.Utils.PlatformId.MacOS);
        Coach.Core.Utils.PlatformInfo.IsMacOS().Should().Be(OperatingSystem.IsMacOS());
        Coach.Core.Utils.PlatformInfo.IsWindows().Should().Be(OperatingSystem.IsWindows());
        Coach.Core.Utils.PlatformInfo.IsLinux().Should().Be(OperatingSystem.IsLinux());
    }
}
