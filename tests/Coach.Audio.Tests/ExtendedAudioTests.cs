using Coach.Audio;
using Coach.Core.Core;
using FluentAssertions;

namespace Coach.Audio.Tests;

public class AudioMathTests
{
    [Fact]
    public void Clamp_LimitsSamplesToUnitRange()
    {
        var clamped = AudioMath.Clamp(new float[] { -2f, 0.5f, 2f });
        clamped.Should().Equal(-1f, 0.5f, 1f);
    }

    [Fact]
    public void MonoFromBuffer_AveragesChannels()
    {
        var mono = AudioMath.MonoFromBuffer(new float[] { 1f, 3f, 2f, 4f }, channels: 2);
        mono.Should().Equal(2f, 3f);
    }

    [Fact]
    public void MonoFromBuffer_ReturnsCopyForMonoInput()
    {
        var input = new float[] { 0.1f, 0.2f };
        AudioMath.MonoFromBuffer(input, channels: 1).Should().Equal(input);
    }
}

public class SampleRingTests
{
    [Fact]
    public void Take_ReturnsChunkWhenEnoughSamples()
    {
        var ring = new SampleRing();
        ring.Extend(new float[] { 1, 2, 3, 4 });
        ring.Take(2).Should().Equal(1f, 2f);
        ring.Count.Should().Be(2);
    }

    [Fact]
    public void Take_ReturnsNullWhenInsufficient()
    {
        var ring = new SampleRing();
        ring.Extend(new float[] { 1 });
        ring.Take(3).Should().BeNull();
    }

    [Fact]
    public void Clear_EmptiesBuffer()
    {
        var ring = new SampleRing();
        ring.Extend(new float[] { 1, 2 });
        ring.Clear();
        ring.Count.Should().Be(0);
    }
}

public class MicOnlyCaptureTests
{
    [Fact]
    public async Task StartAsync_ReturnsFalseWhenDeviceUnavailable()
    {
        var capture = new MicOnlyCapture(sampleRate: 16000, deviceNumber: 9999);
        var channel = Channel.CreateBounded<AudioFrame>(1);
        var started = await capture.StartAsync(channel.Writer);
        started.Should().BeFalse();
        capture.IsRunning.Should().BeFalse();
    }

    [Fact]
    public async Task StopAsync_IsSafeWhenNotStarted()
    {
        var capture = new MicOnlyCapture();
        await capture.StopAsync();
        capture.IsRunning.Should().BeFalse();
    }
}

public class AudioCaptureFactoryExtendedTests
{
    [Fact]
    public void Native_mode_uses_tryNative_result()
    {
        var mock = new MockAudioCapture();
        var selection = AudioCaptureFactory.Create(
            new AudioCaptureSettings { AudioCaptureMode = AudioCaptureMode.Native },
            tryNative: () => mock);

        selection.Source.Should().Be(CaptureSource.Native);
        selection.Capture.Should().BeSameAs(mock);
    }

    [Fact]
    public void Virtual_mode_with_aggregate_device_returns_capture()
    {
        var selection = AudioCaptureFactory.Create(new AudioCaptureSettings
        {
            AudioCaptureMode = AudioCaptureMode.Virtual,
            AggregateDeviceName = "Multi-Output Device"
        }, tryNative: () => null);

        selection.Source.Should().Be(CaptureSource.Virtual);
        selection.Capture.Should().BeOfType<MicOnlyCapture>();
    }

    [Fact]
    public void AppStore_auto_falls_back_to_mic()
    {
        var selection = AudioCaptureFactory.Create(new AudioCaptureSettings
        {
            AudioCaptureMode = AudioCaptureMode.Auto,
            AppStoreEdition = true
        }, tryNative: () => null);

        selection.Source.Should().Be(CaptureSource.Mic);
    }
}

public class CallDetectorExtendedTests
{
    [Fact]
    public async Task RunAsync_DetectsSourceChange()
    {
        var state = 0;
        var backend = new SwitchingBackend(() =>
        {
            state++;
            return state switch
            {
                1 => CallSource.Meet,
                2 => CallSource.Teams,
                _ => null
            };
        });
        var detector = new CallDetector(backend, pollIntervalSeconds: 0.01);
        var sources = new List<CallSource>();
        detector.Detected += s => sources.Add(s);
        detector.Start();
        await Task.Delay(150);
        await detector.StopAsync();
        sources.Should().NotBeEmpty();
    }

    [Fact]
    public async Task RunAsync_EndsCallWhenBackendReturnsNull()
    {
        var backend = new SwitchingBackend(() => null);
        var detector = new CallDetector(backend, pollIntervalSeconds: 0.01);
        detector.ForceDetect(CallSource.Meet);
        var ended = false;
        detector.Ended += () => ended = true;
        detector.Start();
        await Task.Delay(80);
        await detector.StopAsync();
        ended.Should().BeTrue();
    }

    [Fact]
    public void NullBackend_DetectsNothing()
    {
        var backend = new NullCallDetectorBackend();
        backend.DetectAsync().Result.Should().BeNull();
    }
}

internal sealed class SwitchingBackend(Func<CallSource?> next) : ICallDetectorBackend
{
    public Task<CallSource?> DetectAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(next());
}

public class MacCallDetectorBackendTests
{
    [Fact]
    public async Task MacBackend_ReturnsNull()
    {
        if (!OperatingSystem.IsMacOS())
            return;

        var backend = new MacCallDetectorBackend();
        (await backend.DetectAsync()).Should().BeNull();
    }
}

public class MockAudioCaptureExtendedTests
{
    [Fact]
    public async Task StartAsync_SetsRunningUntilStopped()
    {
        var capture = new MockAudioCapture();
        var channel = Channel.CreateBounded<AudioFrame>(2);
        (await capture.StartAsync(channel.Writer)).Should().BeTrue();
        capture.IsRunning.Should().BeTrue();
        await capture.StopAsync();
        capture.IsRunning.Should().BeFalse();
    }
}
