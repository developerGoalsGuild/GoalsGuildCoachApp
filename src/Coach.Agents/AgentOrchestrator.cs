using Coach.Agents.Llm;
using Coach.Core.Config;
using Coach.Core.Core;
using Coach.Core.Outputs;
using Coach.Licensing;
using Coach.Rag.Retrieval;
using Microsoft.Extensions.Logging;

namespace Coach.Agents;

public sealed class AgentOrchestrator
{
    private readonly EventBus _bus;
    private readonly Settings _settings;
    private readonly SuggestionAgent _suggestionAgent;
    private readonly SummaryAgent _summaryAgent;
    private readonly ActionAgent _actionAgent;
    private readonly FeedbackAgent _feedbackAgent;
    private readonly SessionOutputWriter _outputWriter;
    private readonly ILogger<AgentOrchestrator> _logger;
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
        FeedbackAgent feedbackAgent,
        SessionOutputWriter? outputWriter = null,
        ILogger<AgentOrchestrator>? logger = null)
    {
        _bus = eventBus;
        _settings = settings;
        _suggestionAgent = suggestionAgent;
        _summaryAgent = summaryAgent;
        _actionAgent = actionAgent;
        _feedbackAgent = feedbackAgent;
        _outputWriter = outputWriter ?? new SessionOutputWriter(settings);
        _logger = logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger<AgentOrchestrator>.Instance;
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

        var actionList = ExtractActions(actionResult);
        var summaryDict = ToMutableDict(summary);
        var feedbackDict = ToMutableDict(feedback);

        if (!string.IsNullOrWhiteSpace(session.OutputDir))
        {
            try
            {
                await _outputWriter.WriteAsync(
                    session.OutputDir,
                    summaryDict,
                    actionList,
                    feedbackDict,
                    metadata,
                    session.FullTranscript).ConfigureAwait(false);

                await _bus.PublishAsync(EventTopics.StatusChanged, new
                {
                    status = "review",
                    detail = $"Outputs saved to {session.OutputDir}"
                }).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not write session outputs to {OutputDir}", session.OutputDir);
            }
        }

        await _bus.PublishAsync(EventTopics.StatusChanged, new { status = "postcall_ready" }).ConfigureAwait(false);
    }

    private static List<Dictionary<string, object?>> ExtractActions(IReadOnlyDictionary<string, object?> actionResult)
    {
        if (!actionResult.TryGetValue("actions", out var raw) || raw is null)
            return [];

        return raw switch
        {
            IEnumerable<Dictionary<string, object?>> dicts => dicts.ToList(),
            IEnumerable<object> objects => objects
                .Select(TryAsActionDict)
                .Where(d => d is not null)
                .Cast<Dictionary<string, object?>>()
                .ToList(),
            _ => []
        };
    }

    private static Dictionary<string, object?>? TryAsActionDict(object item) =>
        item switch
        {
            Dictionary<string, object?> dict => dict,
            IReadOnlyDictionary<string, object?> readOnly => readOnly.ToDictionary(kv => kv.Key, kv => kv.Value),
            _ => null
        };

    private static Dictionary<string, object?> ToMutableDict(IReadOnlyDictionary<string, object?> source) =>
        source.ToDictionary(kv => kv.Key, kv => kv.Value);

    public async Task ReprocessTranscriptAsync(
        string fullTranscript,
        string language,
        IReadOnlyDictionary<string, object?> sessionMetadata,
        string? outputDir = null,
        IReadOnlyDictionary<string, object?>? fallbackSummary = null,
        IReadOnlyList<Dictionary<string, object?>>? fallbackActions = null,
        IReadOnlyDictionary<string, object?>? fallbackFeedback = null,
        CancellationToken cancellationToken = default)
    {
        LicenseGuard.AssertLicensed(_settings);
        var metadata = sessionMetadata.ToDictionary(kv => kv.Key, kv => kv.Value);
        var summaryFallback = fallbackSummary is not null
            ? ToMutableDict(fallbackSummary)
            : new Dictionary<string, object?>();
        var actionsFallback = fallbackActions?.ToList() ?? [];
        var feedbackFallback = fallbackFeedback is not null
            ? ToMutableDict(fallbackFeedback)
            : new Dictionary<string, object?>();

        var summaryCtx = new Dictionary<string, object?>
        {
            ["full_transcript"] = fullTranscript,
            ["session_metadata"] = metadata,
            ["language"] = language,
        };

        IReadOnlyDictionary<string, object?> summary;
        try
        {
            summary = await _summaryAgent.RunAsync(summaryCtx, cancellationToken).ConfigureAwait(false);
            if (!HasSummaryContent(summary) && summaryFallback.Count > 0)
                summary = summaryFallback;
        }
        catch
        {
            summary = summaryFallback.Count > 0 ? summaryFallback : new Dictionary<string, object?>();
        }
        await _bus.PublishAsync(EventTopics.SummaryReady, summary, cancellationToken).ConfigureAwait(false);

        List<Dictionary<string, object?>> actions;
        try
        {
            var actionResult = await _actionAgent.RunAsync(new Dictionary<string, object?>
            {
                ["summary"] = summary,
                ["full_transcript"] = fullTranscript,
                ["language"] = language,
            }, cancellationToken).ConfigureAwait(false);
            actions = ExtractActions(actionResult);
            if (actions.Count == 0 && actionsFallback.Count > 0)
                actions = actionsFallback;
        }
        catch
        {
            actions = actionsFallback;
        }
        await _bus.PublishAsync(EventTopics.ActionsReady,
            new Dictionary<string, object?> { ["actions"] = actions }, cancellationToken).ConfigureAwait(false);

        IReadOnlyDictionary<string, object?> feedback;
        try
        {
            feedback = await _feedbackAgent.RunAsync(new Dictionary<string, object?>
            {
                ["summary"] = summary,
                ["actions"] = actions,
                ["full_transcript"] = fullTranscript,
                ["language"] = language,
            }, cancellationToken).ConfigureAwait(false);
            if (!HasFeedbackContent(feedback) && feedbackFallback.Count > 0)
                feedback = feedbackFallback;
        }
        catch
        {
            feedback = feedbackFallback.Count > 0 ? feedbackFallback : new Dictionary<string, object?>();
        }
        await _bus.PublishAsync(EventTopics.FeedbackReady, feedback, cancellationToken).ConfigureAwait(false);

        if (!string.IsNullOrWhiteSpace(outputDir))
        {
            try
            {
                await _outputWriter.WriteAsync(
                    outputDir,
                    ToMutableDict(summary),
                    actions,
                    ToMutableDict(feedback),
                    metadata,
                    fullTranscript,
                    cancellationToken).ConfigureAwait(false);
                await _bus.PublishAsync(EventTopics.StatusChanged, new
                {
                    status = "review",
                    detail = $"Outputs saved to {outputDir}"
                }, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not rewrite outputs to {OutputDir}", outputDir);
            }
        }

        await _bus.PublishAsync(EventTopics.StatusChanged, new { status = "postcall_ready" }, cancellationToken)
            .ConfigureAwait(false);
    }

    private static bool HasSummaryContent(IReadOnlyDictionary<string, object?> summary) =>
        !string.IsNullOrWhiteSpace(summary.GetValueOrDefault("executive_summary")?.ToString());

    private static bool HasFeedbackContent(IReadOnlyDictionary<string, object?> feedback) =>
        feedback.ContainsKey("overall_score");
}
