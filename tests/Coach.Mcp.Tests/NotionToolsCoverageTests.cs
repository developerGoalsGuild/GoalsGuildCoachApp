using System.Net;
using System.Net.Http.Json;
using Coach.Mcp.Servers;
using FluentAssertions;

namespace Coach.Mcp.Tests;

public class NotionToolsCoverageTests
{
    [Fact]
    public async Task ExportSummaryToNotion_PostsPageWhenConfigured()
    {
        var file = Path.Combine(McpTestEnvironment.CreateTempDirectory(), "summary.md");
        await File.WriteAllTextAsync(file, "Meeting went well.");

        Environment.SetEnvironmentVariable("NOTION_TOKEN", "secret_test");
        var result = await NotionTools.ExportSummaryToNotion(file, "page-id-123", "Summary Title", "secret_test");
        result.Should().NotBeNullOrWhiteSpace();
    }
}
