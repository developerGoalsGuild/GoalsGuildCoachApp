using Coach.Agents.Llm;
using Coach.Core.Config;
using Coach.Core.Core;
using Coach.Licensing;
using Coach.Rag.Retrieval;

namespace Coach.Agents;

public sealed class AgentOrchestrator
{
    private readonly EventBus _bus;
    private readonly Settings _settings;
    private readonly SuggestionAgent _suggestionAgent;
    private readonly SummaryAgent _summaryAgent;
    private readonly ActionAgent _actionAgent;
    private readonly FeedbackAgent _feedbackAgent;
    private readonly SemaphoreSlim _suggestionLock = new(1, 1);

    private MeetingSession? _session;
    private DateTime _lastSuggestionUtc = DateTime.MinValue;
    private bool _running;
    private readonly List<Dictionary<string, object?>> _liveTips = [];

    public AgentOrchestrator(
        EventBus eventBus,
        Settings settings,
        SuggestionAgent suggestionAgent,
        SummaryAgent summaryAgent,
        ActionAgent actionAgent,
        FeedbackAgent feedbackAgent)
    {
        _bus = eventBus;
        _settings = settings;
        _suggestionAgent = suggestionAgent;
        _summaryAgent = summaryAgent;
        _actionAgent = actionAgent;
        _feedbackAgent = feedbackAgent;
    }

    public void Start()
    {
        _running = true;
        _bus.Subscribe(EventTopics.SessionStarted, OnSessionStartedAsync);
        _bus.Subscribe(EventTopics.TranscriptUpdated, OnTranscriptUpdatedAsync);
        _bus.Subscribe(EventTopics.SessionEnded, OnSessionEndedAsync);
    }

    public void Stop() => _running = false;

    private Task OnSessionStartedAsync(AppEvent evt)
    {
        _session = evt.Payload as MeetingSession;
        _liveTips.Clear();
        _lastSuggestionUtc = DateTime.UtcNow;
        return Task.CompletedTask;
    }

    private async Task OnTranscriptUpdatedAsync(AppEvent evt)
    {
        if (!_running || _session is null)
            return;

        if ((DateTime.UtcNow - _lastSuggestionUtc).TotalSeconds < _settings.SuggestionInterval)
            return;
        if (!await _suggestionLock.WaitAsync(0).ConfigureAwait(false))
            return;

        try
        {
            _lastSuggestionUtc = DateTime.UtcNow;
            await GenerateSuggestionsAsync().ConfigureAwait(false);
        }
        finally
        {
            _suggestionLock.Release();
        }
    }

    private async Task GenerateSuggestionsAsync()
    {
        if (_session is null)
            return;

        LicenseGuard.AssertLicensed(_settings);
        var otherTurns = _session.GetRecentOtherTurns(120);
        var lastQuestion = otherTurns.Count > 0 ? otherTurns[^1] : string.Empty;
        var context = new Dictionary<string, object?>
        {
            ["recent_transcript"] = _session.GetRecentText(120),
            ["last_question"] = lastQuestion,
            ["language"] = _session.DetectedLanguage,
            ["session_id"] = _session.Id,
        };

        try
        {
            var result = await _suggestionAgent.RunAsync(context).ConfigureAwait(false);
            if (result.TryGetValue("suggestions", out var suggestions) && suggestions is List<object> list && list.Count > 0)
            {
                _liveTips.Add(new Dictionary<string, object?>(result));
                await _bus.PublishAsync(EventTopics.SuggestionsReady, result).ConfigureAwait(false);
            }
        }
        catch
        {
            await _bus.PublishAsync(EventTopics.StatusChanged, new { status = "error", detail = "Suggestions unavailable" })
                .ConfigureAwait(false);
        }
    }

    private async Task OnSessionEndedAsync(AppEvent evt)
    {
        try
        {
            LicenseGuard.AssertLicensed(_settings);
        }
        catch
        {
            await _bus.PublishAsync(EventTopics.StatusChanged, new { status = "error", detail = "License invalidated" })
                .ConfigureAwait(false);
            return;
        }

        if (evt.Payload is not Dictionary<string, object?> payload ||
            payload.GetValueOrDefault("session") is not MeetingSession session)
            return;

        var language = payload.GetValueOrDefault("language")?.ToString() ?? session.DetectedLanguage;
        var metadata = session.Metadata().ToDictionary(k => k.Key, v => (object?)v.Value);
        if (_liveTips.Count > 0)
            metadata["live_tips"] = _liveTips;

        var summaryCtx = new Dictionary<string, object?>
        {
            ["full_transcript"] = session.FullTranscript,
            ["session_metadata"] = metadata,
            ["language"] = language,
        };
        var summary = await _summaryAgent.RunAsync(summaryCtx).ConfigureAwait(false);
        await _bus.PublishAsync(EventTopics.SummaryReady, summary).ConfigureAwait(false);

        var actionCtx = new Dictionary<string, object?>
        {
            ["summary"] = summary,
            ["full_transcript"] = session.FullTranscript,
            ["language"] = language,
        };
        var actionResult = await _actionAgent.RunAsync(actionCtx).ConfigureAwait(false);
        await _bus.PublishAsync(EventTopics.ActionsReady, actionResult).ConfigureAwait(false);

        var actions = actionResult.GetValueOrDefault("actions") as IReadOnlyList<object> ?? Array.Empty<object>();
        var feedbackCtx = new Dictionary<string, object?>
        {
            ["summary"] = summary,
            ["actions"] = actions,
            ["full_transcript"] = session.FullTranscript,
            ["language"] = language,
        };
        var feedback = await _feedbackAgent.RunAsync(feedbackCtx).ConfigureAwait(false);
        await _bus.PublishAsync(EventTopics.FeedbackReady, feedback).ConfigureAwait(false);
        await _bus.PublishAsync(EventTopics.StatusChanged, new { status = "postcall_ready" }).ConfigureAwait(false);
    }
}
