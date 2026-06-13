using Coach.Core.Core;
using FluentAssertions;
using BusEventHandler = Coach.Core.Core.EventHandler;

namespace Coach.Core.Tests;

public class EventBusTests
{
    [Fact]
    public async Task PublishAsync_DispatchesToSubscriber()
    {
        await using var bus = new EventBus();
        AppEvent? received = null;
        bus.Subscribe(EventTopics.TranscriptUpdated, evt =>
        {
            received = evt;
            return Task.CompletedTask;
        });

        await bus.DispatchAsync(new AppEvent(EventTopics.TranscriptUpdated, new { text = "hi" }));
        received.Should().NotBeNull();
        received!.Topic.Should().Be(EventTopics.TranscriptUpdated);
    }

    [Fact]
    public async Task Unsubscribe_RemovesHandler()
    {
        await using var bus = new EventBus();
        var count = 0;
        BusEventHandler handler = _ =>
        {
            count++;
            return Task.CompletedTask;
        };

        bus.Subscribe(EventTopics.StatusChanged, handler);
        await bus.DispatchAsync(new AppEvent(EventTopics.StatusChanged));
        bus.Unsubscribe(EventTopics.StatusChanged, handler);
        await bus.DispatchAsync(new AppEvent(EventTopics.StatusChanged));
        count.Should().Be(1);
    }

    [Fact]
    public async Task DispatchAsync_IsolatesHandlerExceptions()
    {
        await using var bus = new EventBus();
        var ok = false;
        bus.Subscribe(EventTopics.Error, _ => throw new InvalidOperationException("boom"));
        bus.Subscribe(EventTopics.Error, _ =>
        {
            ok = true;
            return Task.CompletedTask;
        });

        await bus.DispatchAsync(new AppEvent(EventTopics.Error));
        ok.Should().BeTrue();
    }

    [Fact]
    public async Task DispatchLoopAsync_ProcessesQueuedEvents()
    {
        await using var bus = new EventBus();
        var topics = new List<string>();
        bus.Subscribe(EventTopics.SessionStarted, evt =>
        {
            topics.Add(evt.Topic);
            return Task.CompletedTask;
        });

        using var cts = new CancellationTokenSource();
        var loop = bus.DispatchLoopAsync(cts.Token);
        await bus.PublishAsync(EventTopics.SessionStarted);
        await Task.Delay(100);
        bus.Stop();
        cts.Cancel();
        await loop;

        topics.Should().Contain(EventTopics.SessionStarted);
    }

    [Fact]
    public void EventTopics_ContainExpectedValues()
    {
        EventTopics.SessionDetected.Should().Be("session.detected");
        EventTopics.TranscriptUpdated.Should().Be("transcript.updated");
        EventTopics.LinkedInOptimizeReady.Should().Be("career.linkedin_optimize.ready");
    }
}
