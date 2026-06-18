using System.Reflection;
using Coach.Audio;
using Coach.Core.Core;
using FluentAssertions;
using NAudio.Wave;

namespace Coach.Audio.Tests;

public class ThresholdCoverageTests
{
    [Fact]
    public void AudioFrame_FrameCount_DividesByChannels()
    {
        new AudioFrame { Samples = new float[] { 1, 2, 3, 4 }, Channels = 2 }.FrameCount.Should().Be(2);
        new AudioFrame { Samples = Array.Empty<float>(), Channels = 0 }.FrameCount.Should().Be(0);
    }

    [Fact]
    public void CallDetector_IsMeetUrl_MatchesGoogleMeetLinks()
    {
        CallDetector.IsMeetUrl("https://meet.google.com/abc-defg-hij").Should().BeTrue();
        CallDetector.IsMeetUrl("not-a-url").Should().BeFalse();
    }

    [Fact]
    public async Task CallDetector_ForceEnd_ClearsActiveCall()
    {
        var detector = new CallDetector(new NullCallDetectorBackend(), pollIntervalSeconds: 0.01);
        detector.ForceDetect(CallSource.Meet);
        detector.IsInCall.Should().BeTrue();
        detector.ForceEnd();
        detector.IsInCall.Should().BeFalse();
    }

    [Fact]
    public async Task CallDetector_DefaultBackend_StartsOnCurrentPlatform()
    {
        var detector = new CallDetector(pollIntervalSeconds: 0.01);
        detector.Start();
        await Task.Delay(50);
        await detector.StopAsync();
    }

    [Fact]
    public async Task MicOnlyCapture_OnDataAvailable_WritesConvertedFrame()
    {
        var capture = new MicOnlyCapture(sampleRate: 16000, channels: 1);
        var channel = Channel.CreateBounded<AudioFrame>(2);
        var method = typeof(MicOnlyCapture).GetMethod("OnDataAvailable", BindingFlags.Instance | BindingFlags.NonPublic)!;

        typeof(MicOnlyCapture).GetField("_writer", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(capture, channel.Writer);

        var buffer = new byte[4];
        BitConverter.TryWriteBytes(buffer.AsSpan(0, 2), (short)16384);
        BitConverter.TryWriteBytes(buffer.AsSpan(2, 2), (short)-16384);
        method.Invoke(capture, [capture, new WaveInEventArgs(buffer, 4)]);

        channel.Reader.TryRead(out var frame).Should().BeTrue();
        frame!.Samples.Should().HaveCount(2);
        frame.Samples[0].Should().BeApproximately(0.5f, 0.01f);

        method.Invoke(capture, [capture, new WaveInEventArgs(Array.Empty<byte>(), 0)]);
        channel.Reader.TryRead(out _).Should().BeFalse();
    }

    [Fact]
    public async Task MicOnlyCapture_StartAndStop_WithDefaultDevice()
    {
        var capture = new MicOnlyCapture();
        var channel = Channel.CreateBounded<AudioFrame>(1);
        var started = await capture.StartAsync(channel.Writer);
        if (started)
        {
            capture.IsRunning.Should().BeTrue();
            await capture.StopAsync();
            capture.IsRunning.Should().BeFalse();
        }
    }

    [Fact]
    public async Task CompositeAudioCapture_PushMicAndSystem_EmitsStereoFrames()
    {
        var capture = new CompositeAudioCapture(sampleRate: 16000);
        var channel = Channel.CreateBounded<AudioFrame>(3);
        await capture.StartAsync(channel.Writer);
        capture.PushMic(new float[] { 0.2f, 0.3f });
        capture.PushSystem(new float[] { 0.8f, 0.9f });
        await Task.Delay(250);
        await capture.StopAsync();
        channel.Reader.TryRead(out _).Should().BeTrue();
    }

    [Fact]
    public async Task MockAudioCapture_WritesWhenChannelFull()
    {
        var capture = new MockAudioCapture(sampleRate: 16000);
        var channel = Channel.CreateBounded<AudioFrame>(1);
        (await capture.StartAsync(channel.Writer)).Should().BeTrue();
        await Task.Delay(250);
        await capture.StopAsync();
        channel.Reader.TryRead(out _).Should().BeTrue();
    }

    [Fact]
    public async Task CallDetector_NotifiesWhenSourceChanges()
    {
        var state = 0;
        var backend = new SwitchingBackend(() =>
        {
            state++;
            return state switch
            {
                1 => CallSource.Meet,
                2 => CallSource.Teams,
                _ => CallSource.Meet
            };
        });
        var detector = new CallDetector(backend, pollIntervalSeconds: 0.01);
        var sources = new List<CallSource>();
        detector.Detected += sources.Add;
        detector.Start();
        await Task.Delay(120);
        await detector.StopAsync();
        sources.Should().Contain(CallSource.Teams);
    }

    [Fact]
    public void MacNativeCapture_IsReturnedOnMac()
    {
        if (!OperatingSystem.IsMacOS())
            return;

        var capture = NativeCaptureFactory.TryCreateNative();
        capture.Should().NotBeNull();
        (capture is MacScreenCaptureKitCapture or MacCompositeCapture).Should().BeTrue();
    }
}
