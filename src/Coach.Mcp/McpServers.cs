using System.ComponentModel;
using System.Net.Http.Json;
using System.Text.Json;
using Coach.Core.Config;
using Coach.Rag.Chunking;
using Coach.Rag.Embedding;
using Coach.Rag.Ingestion;
using Coach.Rag.Retrieval;
using Coach.Rag.Storage;
using Coach.Transcription;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ModelContextProtocol.Server;

namespace Coach.Mcp.Servers;

[McpServerToolType]
public static class TranscriptionTools
{
    [McpServerTool, Description("Return the last N seconds of transcribed text from the active session.")]
    public static string GetLiveTranscript(int seconds = 60) =>
        LiveTranscriptStore.GetLiveText(seconds);

    [McpServerTool, Description("Return the complete transcript for the current session.")]
    public static string GetFullTranscript() =>
        LiveTranscriptStore.GetFullText();

    [McpServerTool, Description("Search the transcript for a keyword or phrase.")]
    public static string SearchTranscript(string query) =>
        JsonSerializer.Serialize(LiveTranscriptStore.Search(query));

    [McpServerTool, Description("List past meeting sessions.")]
    public static string ListSessions(string? sessionsDirectory = null) =>
        JsonSerializer.Serialize(SessionTranscriptPaths.ListSessionFolders(SessionTranscriptPaths.ResolveSessionsDirectory(sessionsDirectory)));

    [McpServerTool, Description("Get transcript for a past session by session folder name.")]
    public static string GetSessionTranscript(string sessionFolder, string? sessionsDirectory = null)
    {
        var text = SessionTranscriptPaths.ReadSessionTranscript(
            SessionTranscriptPaths.ResolveSessionsDirectory(sessionsDirectory),
            sessionFolder);
        return text ?? $"Session '{sessionFolder}' not found";
    }
}

[McpServerToolType]
public static class RagTools
{
    private static RagStack? _stack;

    public static void Configure(RagStack stack) => _stack = stack;

    [McpServerTool, Description("Semantic search in the HR knowledge base.")]
    public static async Task<string> SearchKnowledgeBase(string query, int nResults = 5)
    {
        Ensure();
        var chunks = await _stack!.Retriever.QueryAsync(query, nResults).ConfigureAwait(false);
        return _stack.Retriever.FormatContext(chunks);
    }

    [McpServerTool, Description("Ingest a PDF, DOCX, or TXT file into the knowledge base.")]
    public static async Task<string> IngestDocument(string filePath)
    {
        Ensure();
        var result = await _stack!.Ingestor.IngestAsync(filePath).ConfigureAwait(false);
        return JsonSerializer.Serialize(result);
    }

    [McpServerTool, Description("List all documents in the knowledge base.")]
    public static string ListDocuments()
    {
        Ensure();
        return JsonSerializer.Serialize(_stack!.Ingestor.ListDocuments());
    }

    [McpServerTool, Description("Remove a document from the knowledge base by doc_id.")]
    public static async Task<string> DeleteDocument(string docId)
    {
        Ensure();
        var ok = await _stack!.Ingestor.DeleteAsync(docId).ConfigureAwait(false);
        return ok ? "Deleted: true" : "Deleted: false";
    }

    private static void Ensure()
    {
        if (_stack is null)
            throw new InvalidOperationException("RagTools not configured.");
    }
}

[McpServerToolType]
public static class CalendarTools
{
    [McpServerTool, Description("Create an iCal (.ics) calendar event file.")]
    public static async Task<string> CreateCalendarEvent(string title, string dueDate, string description = "", string outputPath = "data/sessions", int durationMinutes = 60)
    {
        Directory.CreateDirectory(outputPath);
        var path = Path.Combine(outputPath, "meeting.ics");
        await File.WriteAllTextAsync(path, BuildIcs(title, description, dueDate, durationMinutes)).ConfigureAwait(false);
        return path;
    }

    [McpServerTool, Description("Create iCal events for a list of action items.")]
    public static async Task<string> CreateEventsFromActions(JsonElement actions, string outputDir)
    {
        Directory.CreateDirectory(outputDir);
        var path = Path.Combine(outputDir, "meeting.ics");
        var lines = new List<string> { "BEGIN:VCALENDAR", "VERSION:2.0", "PRODID:-//GoalsGuild Coach//EN" };
        if (actions.ValueKind == JsonValueKind.Array)
        {
            foreach (var action in actions.EnumerateArray())
            {
                var title = action.TryGetProperty("title", out var t) ? t.GetString() ?? "Action" : "Action";
                var due = action.TryGetProperty("due_date", out var d) ? d.GetString() ?? DateTime.UtcNow.ToString("yyyy-MM-dd") : DateTime.UtcNow.ToString("yyyy-MM-dd");
                lines.Add("BEGIN:VEVENT");
                lines.Add($"SUMMARY:{title}");
                lines.Add($"DTSTART;VALUE=DATE:{due.Replace("-", string.Empty)}");
                lines.Add("END:VEVENT");
            }
        }

        lines.Add("END:VCALENDAR");
        await File.WriteAllTextAsync(path, string.Join('\n', lines)).ConfigureAwait(false);
        return path;
    }

    private static string BuildIcs(string title, string description, string dueDate, int durationMinutes) =>
        string.Join('\n', new[]
        {
            "BEGIN:VCALENDAR",
            "VERSION:2.0",
            "PRODID:-//GoalsGuild Coach//EN",
            "BEGIN:VEVENT",
            $"SUMMARY:{title}",
            $"DESCRIPTION:{description}",
            $"DTSTART;VALUE=DATE:{dueDate.Replace("-", string.Empty)}",
            "END:VEVENT",
            "END:VCALENDAR",
        });
}

[McpServerToolType]
public static class NotionTools
{
    [McpServerTool, Description("List accessible Notion databases.")]
    public static async Task<string> GetNotionDatabases(string? notionToken = null)
    {
        var token = notionToken ?? Environment.GetEnvironmentVariable("NOTION_TOKEN");
        if (string.IsNullOrWhiteSpace(token))
            return "Error: NOTION_TOKEN not set";

        using var client = new HttpClient();
        client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
        client.DefaultRequestHeaders.Add("Notion-Version", "2022-06-28");
        using var response = await client.PostAsJsonAsync("https://api.notion.com/v1/search", new { filter = new { value = "database", property = "object" } }).ConfigureAwait(false);
        return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
    }

    [McpServerTool, Description("Export a meeting summary as a new Notion page.")]
    public static async Task<string> ExportSummaryToNotion(string summaryFile, string parentPageId, string title = "Meeting Summary", string? notionToken = null)
    {
        if (!File.Exists(summaryFile))
            return $"File not found: {summaryFile}";

        var token = notionToken ?? Environment.GetEnvironmentVariable("NOTION_TOKEN");
        if (string.IsNullOrWhiteSpace(token))
            return "Error: NOTION_TOKEN not set";

        var content = await File.ReadAllTextAsync(summaryFile).ConfigureAwait(false);
        using var client = new HttpClient();
        client.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
        client.DefaultRequestHeaders.Add("Notion-Version", "2022-06-28");
        var payload = new
        {
            parent = new { page_id = parentPageId },
            properties = new { title = new { title = new[] { new { text = new { content = title } } } } },
            children = new[]
            {
                new
                {
                    @object = "block",
                    type = "paragraph",
                    paragraph = new { rich_text = new[] { new { type = "text", text = new { content = content[..Math.Min(content.Length, 2000)] } } } },
                },
            },
        };
        using var response = await client.PostAsJsonAsync("https://api.notion.com/v1/pages", payload).ConfigureAwait(false);
        return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
    }
}

public sealed class RagStack
{
    public required DocumentIngestor Ingestor { get; init; }
    public required RagRetriever Retriever { get; init; }

    public static RagStack Create(Settings settings, HttpClient httpClient)
    {
        settings.EnsureDirs();
        var chunker = new SmartChunker(settings.RagChunkSize, settings.RagChunkOverlap);
        var embedder = EmbedderFactory.Create(settings, httpClient);
        var dbPath = Path.Combine(settings.ChromaDbDir, "vectors.db");
        var store = new SqliteVectorStore(dbPath);
        store.Initialize();
        var ingestor = new DocumentIngestor(chunker, embedder, store);
        var retriever = new RagRetriever(embedder, store);
        return new RagStack { Ingestor = ingestor, Retriever = retriever };
    }
}

public static class McpServerHost
{
    public static IHost BuildTranscriptionServer()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddMcpServer().WithStdioServerTransport().WithToolsFromAssembly(typeof(TranscriptionTools).Assembly);
        return builder.Build();
    }

    public static IHost BuildRagServer(Settings settings, HttpClient httpClient)
    {
        var stack = RagStack.Create(settings, httpClient);
        RagTools.Configure(stack);
        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddMcpServer().WithStdioServerTransport().WithToolsFromAssembly(typeof(RagTools).Assembly);
        return builder.Build();
    }

    public static IHost BuildCalendarServer()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddMcpServer().WithStdioServerTransport().WithToolsFromAssembly(typeof(CalendarTools).Assembly);
        return builder.Build();
    }

    public static IHost BuildNotionServer()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddMcpServer().WithStdioServerTransport().WithToolsFromAssembly(typeof(NotionTools).Assembly);
        return builder.Build();
    }
}
