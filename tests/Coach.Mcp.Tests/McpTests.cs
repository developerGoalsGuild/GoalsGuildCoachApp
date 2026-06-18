using System.Text.Json;
using Coach.Mcp.Servers;
using Coach.Transcription;

namespace Coach.Mcp.Tests;

[CollectionDefinition("LiveTranscript", DisableParallelization = true)]
public sealed class LiveTranscriptCollection;

[CollectionDefinition("McpRagTools", DisableParallelization = true)]
public sealed class McpRagToolsCollection;

[Collection("LiveTranscript")]
public class TranscriptionToolsTests
{
    [Fact]
    public void GetLiveTranscript_ReturnsRecentSegments()
    {
        LiveTranscriptStore.ResetForTesting();
        LiveTranscriptStore.Append(new LiveTranscriptEntry("Hello", 0));
        LiveTranscriptStore.Append(new LiveTranscriptEntry("World", 5));
        var text = TranscriptionTools.GetLiveTranscript(60);
        Assert.Contains("Hello", text);
        Assert.Contains("World", text);
    }

    [Fact]
    public void SearchTranscript_FindsMatches()
    {
        LiveTranscriptStore.ResetForTesting();
        LiveTranscriptStore.Append(new LiveTranscriptEntry("behavioral question", 0));
        var json = TranscriptionTools.SearchTranscript("behavioral");
        Assert.Contains("behavioral", json);
    }
}

public class CalendarToolsTests
{
    [Fact]
    public async Task CreateCalendarEvent_WritesIcsFile()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"coach-cal-{Guid.NewGuid():N}");
        var path = await CalendarTools.CreateCalendarEvent("Follow up", "2026-06-12", outputPath: dir);
        Assert.True(File.Exists(path));
        Directory.Delete(dir, true);
    }

    [Fact]
    public async Task CreateEventsFromActions_WritesIcsFile()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"coach-cal-{Guid.NewGuid():N}");
        using var doc = JsonDocument.Parse("""[{"title":"Task","due_date":"2026-06-12"}]""");
        var path = await CalendarTools.CreateEventsFromActions(doc.RootElement, dir);
        Assert.True(File.Exists(path));
        Directory.Delete(dir, true);
    }
}

public class NotionToolsTests
{
    [Fact]
    public async Task GetNotionDatabases_ReturnsErrorWithoutToken()
    {
        var previous = Environment.GetEnvironmentVariable("NOTION_TOKEN");
        try
        {
            Environment.SetEnvironmentVariable("NOTION_TOKEN", "");
            var result = await NotionTools.GetNotionDatabases(notionToken: "");
            Assert.Contains("NOTION_TOKEN", result);
        }
        finally
        {
            Environment.SetEnvironmentVariable("NOTION_TOKEN", previous);
        }
    }
}
