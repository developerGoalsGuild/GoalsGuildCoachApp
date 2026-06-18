using System.Text.Json;
using Coach.Core.Config;
using Coach.Core.Core;
using FluentAssertions;

namespace Coach.Core.Tests;

public class SessionManagerTests
{
    [Fact]
    public async Task StartSessionAsync_PublishesStartedEvent()
    {
        var bus = new EventBus();
        var settings = new Settings
        {
            SessionsDir = TestEnvironment.CreateTempDirectory()
        };
        settings.Normalize();
        var manager = new SessionManager(bus, settings);

        MeetingSession? published = null;
        bus.Subscribe(EventTopics.SessionStarted, evt =>
        {
            published = evt.Payload as MeetingSession;
            return Task.CompletedTask;
        });

        var session = await manager.StartSessionAsync(CallSource.Manual, "My Interview");
        session.Should().NotBeNull();
        published.Should().BeSameAs(session);
        manager.HasActiveSession.Should().BeTrue();
        File.Exists(Path.Combine(session!.OutputDir!, "manifest.json")).Should().BeTrue();
    }

    [Fact]
    public async Task StartSessionAsync_RejectsSecondActiveSession()
    {
        var settings = new Settings { SessionsDir = TestEnvironment.CreateTempDirectory() };
        settings.Normalize();
        var manager = new SessionManager(new EventBus(), settings);

        await manager.StartSessionAsync(CallSource.Teams, "One");
        var second = await manager.StartSessionAsync(CallSource.Meet, "Two");
        second.Should().BeNull();
    }

    [Fact]
    public async Task StartSessionAsync_ManualRequiresTitle()
    {
        var settings = new Settings { SessionsDir = TestEnvironment.CreateTempDirectory() };
        settings.Normalize();
        var manager = new SessionManager(new EventBus(), settings);
        var session = await manager.StartSessionAsync(CallSource.Manual);
        session.Should().BeNull();
    }

    [Fact]
    public async Task EndSessionAsync_PublishesEndedPayload()
    {
        var bus = new EventBus();
        var settings = new Settings { SessionsDir = TestEnvironment.CreateTempDirectory() };
        settings.Normalize();
        var manager = new SessionManager(bus, settings);
        await manager.StartSessionAsync(CallSource.Teams, "End Test");

        Dictionary<string, object?>? payload = null;
        bus.Subscribe(EventTopics.SessionEnded, evt =>
        {
            payload = evt.Payload as Dictionary<string, object?>;
            return Task.CompletedTask;
        });

        await manager.EndSessionAsync();
        payload.Should().NotBeNull();
        payload!.Should().ContainKey("full_transcript");
        payload.Should().ContainKey("session_metadata");
    }

    [Fact]
    public async Task StartSessionAsync_AllowsNewSessionAfterPreviousEnded()
    {
        var settings = new Settings { SessionsDir = TestEnvironment.CreateTempDirectory() };
        settings.Normalize();
        var manager = new SessionManager(new EventBus(), settings);

        await manager.StartSessionAsync(CallSource.Teams, "First");
        await manager.EndSessionAsync();
        manager.HasActiveSession.Should().BeFalse();

        var second = await manager.StartSessionAsync(CallSource.Meet, "Second");
        second.Should().NotBeNull();
        manager.HasActiveSession.Should().BeTrue();
    }

    [Fact]
    public void WriteInitialSessionManifest_WritesStub()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        var session = new MeetingSession();
        session.Start(CallSource.Manual, temp, "Stub Session");

        SessionManager.WriteInitialSessionManifest(session);
        var manifest = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(
            File.ReadAllText(Path.Combine(session.OutputDir!, "manifest.json")))!;

        manifest["name"].GetString().Should().Be("Stub Session");
        manifest["actions"].GetArrayLength().Should().Be(0);
    }
}
