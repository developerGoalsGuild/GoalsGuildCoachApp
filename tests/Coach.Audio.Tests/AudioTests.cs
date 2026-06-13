using Coach.Audio;
using Coach.Core.Core;

namespace Coach.Audio.Tests;

public class ResamplerTests
{
    [Fact]
    public void ResampleMono_downsamples_to_target_rate()
    {
        var input = Enumerable.Range(0, 100).Select(i => (float)i / 100f).ToArray();
        var output = Resampler.ResampleMono(input, 44100, 16000);
        Assert.InRange(output.Length, 30, 40);
    }

    [Fact]
    public void ResampleMono_returns_copy_when_rates_match()
    {
        var input = new float[] { 0.1f, 0.2f, 0.3f };
        var output = Resampler.ResampleMono(input, 16000, 16000);
        Assert.Equal(input, output);
    }
}

public class CompositeAudioCaptureTests
{
    [Fact]
    public async Task Composite_merges_system_and_mic_into_stereo_frames()
    {
        var capture = new CompositeAudioCapture(sampleRate: 16000);
        var channel = Channel.CreateBounded<AudioFrame>(10);
        await capture.StartAsync(channel.Writer);

        capture.PushSystem(Enumerable.Repeat(0.5f, AudioCaptureConstants.ChunkFrames).ToArray());
        capture.PushMic(Enumerable.Repeat(0.25f, AudioCaptureConstants.ChunkFrames).ToArray());

        await Task.Delay(200);
        await capture.StopAsync();

        Assert.True(channel.Reader.TryRead(out var frame));
        Assert.Equal(2, frame.Channels);
        Assert.True(frame.Samples.Length >= AudioCaptureConstants.ChunkFrames * 2);
    }
}

public class AudioCaptureFactoryTests
{
    [Fact]
    public void Auto_mode_falls_back_to_mic_when_native_unavailable()
    {
        var selection = AudioCaptureFactory.Create(
            new AudioCaptureSettings
            {
                AudioCaptureMode = AudioCaptureMode.Auto,
                AggregateDeviceName = "",
                BlackholeDeviceName = ""
            },
            tryNative: () => null);

        Assert.Equal(CaptureSource.Mic, selection.Source);
        Assert.True(selection.MicOnlyMode);
        Assert.IsType<MicOnlyCapture>(selection.Capture);
    }

    [Fact]
    public void Mic_only_mode_selects_microphone_capture()
    {
        var selection = AudioCaptureFactory.Create(new AudioCaptureSettings
        {
            AudioCaptureMode = AudioCaptureMode.MicOnly
        }, tryNative: () => null);

        Assert.Equal(CaptureSource.Mic, selection.Source);
        Assert.Equal(1, selection.ChannelCount);
    }

    [Fact]
    public void Unknown_native_uses_demo_mock_capture()
    {
        var selection = AudioCaptureFactory.Create(new AudioCaptureSettings
        {
            AudioCaptureMode = AudioCaptureMode.Virtual,
            AppStoreEdition = true
        }, tryNative: () => null);

        Assert.True(selection.IsDemo || selection.Source == CaptureSource.Mic);
    }
}

public class CallDetectorTests
{
    [Fact]
    public async Task ForceDetect_and_ForceEnd_invoke_callbacks()
    {
        var backend = new ScriptedCallDetectorBackend(null);
        var detector = new CallDetector(backend, pollIntervalSeconds: 0.05);
        CallSource? detected = null;
        var ended = false;
        detector.Detected += source => detected = source;
        detector.Ended += () => ended = true;

        detector.ForceDetect(CallSource.Meet);
        Assert.Equal(CallSource.Meet, detected);
        Assert.True(detector.IsInCall);

        detector.ForceEnd();
        Assert.True(ended);
        Assert.False(detector.IsInCall);

        await detector.StopAsync();
    }

    [Fact]
    public void IsMeetUrl_requires_meeting_code()
    {
        Assert.True(CallDetector.IsMeetUrl("https://meet.google.com/abc-defg-hij"));
        Assert.False(CallDetector.IsMeetUrl("https://meet.google.com/"));
    }
}

internal sealed class ScriptedCallDetectorBackend(CallSource? source) : ICallDetectorBackend
{
    public Task<CallSource?> DetectAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(source);
}

public class MockAudioCaptureTests
{
    [Fact]
    public async Task Mock_capture_streams_silence_frames()
    {
        var capture = new MockAudioCapture();
        var channel = Channel.CreateBounded<AudioFrame>(5);
        Assert.True(await capture.StartAsync(channel.Writer));
        await Task.Delay(150);
        await capture.StopAsync();
        Assert.False(capture.IsRunning);
        Assert.True(channel.Reader.TryRead(out _));
    }
}
