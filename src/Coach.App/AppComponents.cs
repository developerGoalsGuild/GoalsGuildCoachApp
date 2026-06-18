using Coach.Agents;
using Coach.Agents.Career;
using Coach.Agents.Llm;
using Coach.Agents.Practice;
using Coach.Audio;
using Coach.Core.Config;
using Coach.Core.Core;
using Coach.Licensing;
using Coach.Rag.Ingestion;
using Coach.Rag.Retrieval;
using Coach.Rag.Watching;
using Coach.Transcription;

namespace Coach.App;

public sealed class AppComponents : IAsyncDisposable
{
    public required Settings Settings { get; init; }
    public required EventBus EventBus { get; init; }
    public required SessionManager SessionManager { get; init; }
    public required CaptureSelection CaptureSelection { get; init; }
    public required TranscriptionPipeline Pipeline { get; init; }
    public required ITranscriptionEngine TranscriptionEngine { get; set; }
    public required AgentOrchestrator Orchestrator { get; init; }
    public required LicenseService LicenseService { get; init; }
    public required DocumentIngestor Ingestor { get; init; }
    public required RagRetriever Retriever { get; init; }
    public required ILlmClient LlmClient { get; init; }
    public DocsWatcher? DocsWatcher { get; init; }
    public InterviewAgent? PracticeAgent { get; init; }
    public DuckDuckGoResearchService? Researcher { get; init; }
    public CvAgent? CvAgent { get; init; }
    public CoverLetterAgent? CoverLetterAgent { get; init; }
    public MatchAgent? MatchAgent { get; init; }
    public KeywordAgent? KeywordAgent { get; init; }
    public LinkedInAgent? LinkedInAgent { get; init; }

    public async ValueTask DisposeAsync()
    {
        Orchestrator.Stop();
        EventBus.Stop();
        await EventBus.DisposeAsync();
        await LlmClient.DisposeAsync();
    }
}
