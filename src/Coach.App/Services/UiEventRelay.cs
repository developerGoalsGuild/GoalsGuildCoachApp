using Coach.Core.Core;

namespace Coach.App.Services;

public sealed class UiEventRelay
{
    public event Action<MeetingSession>? SessionStarted;
    public event Action<object?>? SessionEnded;
    public event Action<string, string, string, string>? TranscriptSegment;
    public event Action<Dictionary<string, object?>>? SuggestionsReady;
    public event Action<Dictionary<string, object?>>? SummaryReady;
    public event Action<Dictionary<string, object?>>? ActionsReady;
    public event Action<Dictionary<string, object?>>? FeedbackReady;
    public event Action<string, string, double, double>? StatusChanged;
    public event Action<string, int>? DocumentIngested;
    public event Action<bool>? SpeakerSwapChanged;
    public event Action<Dictionary<string, object?>>? CvReshapeReady;
    public event Action<Dictionary<string, object?>>? CoverLetterReady;
    public event Action<Dictionary<string, object?>>? JdMatchReady;
    public event Action<Dictionary<string, object?>>? KeywordAnalysisReady;
    public event Action<Dictionary<string, object?>>? LinkedInOptimizeReady;

    public void Subscribe(EventBus bus)
    {
        bus.Subscribe(EventTopics.SessionStarted, OnSessionStartedAsync);
        bus.Subscribe(EventTopics.SessionEnded, OnSessionEndedAsync);
        bus.Subscribe(EventTopics.TranscriptSegment, OnTranscriptSegmentAsync);
        bus.Subscribe(EventTopics.SuggestionsReady, OnSuggestionsReadyAsync);
        bus.Subscribe(EventTopics.SummaryReady, OnSummaryReadyAsync);
        bus.Subscribe(EventTopics.ActionsReady, OnActionsReadyAsync);
        bus.Subscribe(EventTopics.FeedbackReady, OnFeedbackReadyAsync);
        bus.Subscribe(EventTopics.StatusChanged, OnStatusChangedAsync);
        bus.Subscribe(EventTopics.DocumentIngested, OnDocumentIngestedAsync);
        bus.Subscribe(EventTopics.CvReshapeReady, OnCvReshapeReadyAsync);
        bus.Subscribe(EventTopics.CoverLetterReady, OnCoverLetterReadyAsync);
        bus.Subscribe(EventTopics.JdMatchReady, OnJdMatchReadyAsync);
        bus.Subscribe(EventTopics.KeywordAnalysisReady, OnKeywordAnalysisReadyAsync);
        bus.Subscribe(EventTopics.LinkedInOptimizeReady, OnLinkedInOptimizeReadyAsync);
    }

    private Task OnSessionStartedAsync(AppEvent evt)
    {
        if (evt.Payload is MeetingSession session)
            UiThread.Post(() => SessionStarted?.Invoke(session));
        return Task.CompletedTask;
    }

    private Task OnSessionEndedAsync(AppEvent evt)
    {
        UiThread.Post(() => SessionEnded?.Invoke(evt.Payload));
        return Task.CompletedTask;
    }

    private Task OnTranscriptSegmentAsync(AppEvent evt)
    {
        if (evt.Payload is TranscriptSegment seg)
        {
            var mins = (int)(seg.StartTs / 60);
            var secs = (int)(seg.StartTs % 60);
            var ts = $"{mins:00}:{secs:00}";
            UiThread.Post(() => TranscriptSegment?.Invoke(seg.Text, ts, seg.Language, seg.Speaker));
        }

        return Task.CompletedTask;
    }

    private Task OnSuggestionsReadyAsync(AppEvent evt)
    {
        var payload = PayloadHelper.AsDictionary(evt.Payload);
        UiThread.Post(() => SuggestionsReady?.Invoke(payload));
        return Task.CompletedTask;
    }

    private Task OnSummaryReadyAsync(AppEvent evt)
    {
        UiThread.Post(() => SummaryReady?.Invoke(PayloadHelper.AsDictionary(evt.Payload)));
        return Task.CompletedTask;
    }

    private Task OnActionsReadyAsync(AppEvent evt)
    {
        UiThread.Post(() => ActionsReady?.Invoke(PayloadHelper.AsDictionary(evt.Payload)));
        return Task.CompletedTask;
    }

    private Task OnFeedbackReadyAsync(AppEvent evt)
    {
        UiThread.Post(() => FeedbackReady?.Invoke(PayloadHelper.AsDictionary(evt.Payload)));
        return Task.CompletedTask;
    }

    private Task OnStatusChangedAsync(AppEvent evt)
    {
        var payload = PayloadHelper.AsDictionary(evt.Payload);
        var status = payload.GetValueOrDefault("status")?.ToString() ?? "";
        var detail = payload.GetValueOrDefault("detail")?.ToString() ?? "";
        var bh = PayloadHelper.ReadDouble(payload, "bh_rms");
        var mic = PayloadHelper.ReadDouble(payload, "mic_rms");
        UiThread.Post(() => StatusChanged?.Invoke(status, detail, bh, mic));
        return Task.CompletedTask;
    }

    private Task OnDocumentIngestedAsync(AppEvent evt)
    {
        var payload = PayloadHelper.AsDictionary(evt.Payload);
        var filename = payload.GetValueOrDefault("filename")?.ToString() ?? "";
        var chunks = payload.GetValueOrDefault("chunks") switch
        {
            int i => i,
            long l => (int)l,
            _ => int.TryParse(payload.GetValueOrDefault("chunks")?.ToString(), out var parsed) ? parsed : 0
        };
        UiThread.Post(() => DocumentIngested?.Invoke(filename, chunks));
        return Task.CompletedTask;
    }

    private Task OnCvReshapeReadyAsync(AppEvent evt)
    {
        UiThread.Post(() => CvReshapeReady?.Invoke(PayloadHelper.AsDictionary(evt.Payload)));
        return Task.CompletedTask;
    }

    private Task OnCoverLetterReadyAsync(AppEvent evt)
    {
        UiThread.Post(() => CoverLetterReady?.Invoke(PayloadHelper.AsDictionary(evt.Payload)));
        return Task.CompletedTask;
    }

    private Task OnJdMatchReadyAsync(AppEvent evt)
    {
        UiThread.Post(() => JdMatchReady?.Invoke(PayloadHelper.AsDictionary(evt.Payload)));
        return Task.CompletedTask;
    }

    private Task OnKeywordAnalysisReadyAsync(AppEvent evt)
    {
        UiThread.Post(() => KeywordAnalysisReady?.Invoke(PayloadHelper.AsDictionary(evt.Payload)));
        return Task.CompletedTask;
    }

    private Task OnLinkedInOptimizeReadyAsync(AppEvent evt)
    {
        UiThread.Post(() => LinkedInOptimizeReady?.Invoke(PayloadHelper.AsDictionary(evt.Payload)));
        return Task.CompletedTask;
    }
}
