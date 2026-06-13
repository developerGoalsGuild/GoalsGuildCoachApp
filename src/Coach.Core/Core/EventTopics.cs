namespace Coach.Core.Core;

public static class EventTopics
{
    public const string SessionDetected = "session.detected";
    public const string SessionStarted = "session.started";
    public const string SessionEnded = "session.ended";

    public const string TranscriptUpdated = "transcript.updated";
    public const string TranscriptSegment = "transcript.segment";

    public const string SuggestionsReady = "suggestions.ready";
    public const string SummaryReady = "summary.ready";
    public const string ActionsReady = "actions.ready";
    public const string FeedbackReady = "feedback.ready";
    public const string CvReshapeReady = "career.cv_reshape.ready";
    public const string CoverLetterReady = "career.cover_letter.ready";
    public const string JdMatchReady = "career.jd_match.ready";
    public const string KeywordAnalysisReady = "career.keyword_analysis.ready";
    public const string LinkedInOptimizeReady = "career.linkedin_optimize.ready";

    public const string DocumentIngested = "document.ingested";
    public const string DocumentDeleted = "document.deleted";

    public const string StatusChanged = "status.changed";
    public const string Error = "error";
}
