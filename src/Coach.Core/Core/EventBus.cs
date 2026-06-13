using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Coach.Core.Core;

public delegate Task EventHandler(AppEvent appEvent);

public sealed class EventBus : IAsyncDisposable
{
    private readonly ConcurrentDictionary<string, List<EventHandler>> _subscribers = new();
    private readonly ConcurrentQueue<AppEvent> _queue = new();
    private readonly ILogger<EventBus> _logger;
    private readonly SemaphoreSlim _signal = new(0);
    private CancellationTokenSource? _cts;
    private Task? _dispatchTask;
    private volatile bool _running;

    public EventBus(ILogger<EventBus>? logger = null)
    {
        _logger = logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger<EventBus>.Instance;
    }

    public void Subscribe(string topic, EventHandler handler)
    {
        var handlers = _subscribers.GetOrAdd(topic, _ => new List<EventHandler>());
        lock (handlers)
            handlers.Add(handler);
        _logger.LogDebug("Subscribed to {Topic}", topic);
    }

    public void Unsubscribe(string topic, EventHandler handler)
    {
        if (!_subscribers.TryGetValue(topic, out var handlers))
            return;

        lock (handlers)
            handlers.Remove(handler);
    }

    public async ValueTask PublishAsync(string topic, object? payload = null, CancellationToken cancellationToken = default)
    {
        var appEvent = new AppEvent(topic, payload);
        _queue.Enqueue(appEvent);
        _signal.Release();

        if (!_running)
            await DispatchAsync(appEvent).ConfigureAwait(false);
    }

    public void PublishSync(string topic, object? payload = null)
    {
        _ = PublishAsync(topic, payload);
    }

    public void Start()
    {
        if (_running)
            return;

        _cts = new CancellationTokenSource();
        _running = true;
        _dispatchTask = Task.Run(() => DispatchLoopAsync(_cts.Token));
        _logger.LogInformation("EventBus dispatch loop started");
    }

    public void Stop()
    {
        _running = false;
        _cts?.Cancel();
        _signal.Release();
    }

    public async Task DispatchLoopAsync(CancellationToken cancellationToken = default)
    {
        _running = true;
        while (_running && !cancellationToken.IsCancellationRequested)
        {
            try
            {
                await _signal.WaitAsync(TimeSpan.FromSeconds(1), cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            while (_queue.TryDequeue(out var appEvent))
                await DispatchAsync(appEvent).ConfigureAwait(false);
        }
    }

    public async Task DispatchAsync(AppEvent appEvent)
    {
        if (!_subscribers.TryGetValue(appEvent.Topic, out var handlers) || handlers.Count == 0)
        {
            _logger.LogDebug("No handlers for topic: {Topic}", appEvent.Topic);
            return;
        }

        List<EventHandler> snapshot;
        lock (handlers)
            snapshot = handlers.ToList();

        var tasks = snapshot.Select(handler => InvokeSafeAsync(handler, appEvent)).ToArray();
        await Task.WhenAll(tasks).ConfigureAwait(false);
    }

    private async Task InvokeSafeAsync(EventHandler handler, AppEvent appEvent)
    {
        try
        {
            await handler(appEvent).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Handler error for topic {Topic}", appEvent.Topic);
        }
    }

    public async ValueTask DisposeAsync()
    {
        Stop();
        if (_dispatchTask is not null)
        {
            try
            {
                await _dispatchTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        }

        _cts?.Dispose();
        _signal.Dispose();
    }
}
