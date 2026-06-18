using Coach.Core.Config;
using Coach.Mcp.Servers;
using Microsoft.Extensions.Hosting;

var server = args.Length > 0 ? args[0].Trim().ToLowerInvariant() : "transcription";
var settings = SettingsProvider.GetSettings();
settings.EnsureDirs();

using var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(120) };
using IHost host = server switch
{
    "transcription" or "stt" => McpServerHost.BuildTranscriptionServer(),
    "calendar" or "ical" => McpServerHost.BuildCalendarServer(),
    "notion" => McpServerHost.BuildNotionServer(),
    "rag" => McpServerHost.BuildRagServer(settings, httpClient),
    _ => throw new ArgumentException(
        $"Unknown MCP server '{server}'. Use: transcription, rag, calendar, notion")
};

await host.RunAsync();
