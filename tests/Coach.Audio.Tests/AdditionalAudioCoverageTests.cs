using Coach.Audio;
using FluentAssertions;

namespace Coach.Audio.Tests;

public class NativeCaptureFactoryExtendedTests
{
    [Fact]
    public void TryCreateNative_ReturnsCaptureOnMac()
    {
        if (!OperatingSystem.IsMacOS())
            return;

        NativeCaptureFactory.TryCreateNative().Should().NotBeNull();
    }

    [Fact]
    public void AudioCaptureFactory_demo_mode_when_all_modes_exhausted()
    {
        var selection = AudioCaptureFactory.Create(new AudioCaptureSettings
        {
            AudioCaptureMode = AudioCaptureMode.Virtual,
            AggregateDeviceName = "",
            BlackholeDeviceName = ""
        }, tryNative: () => null);

        selection.IsDemo.Should().BeTrue();
    }
}

public class CompositeAudioCaptureExtendedTests
{
    [Fact]
    public async Task Composite_pushes_silence_when_no_input()
    {
        var capture = new CompositeAudioCapture(sampleRate: 16000);
        var channel = Channel.CreateBounded<AudioFrame>(5);
        await capture.StartAsync(channel.Writer);
        await Task.Delay(150);
        await capture.StopAsync();
        channel.Reader.TryRead(out _).Should().BeTrue();
    }
}

public class CallDetectorPlatformBackendTests
{
    [Fact]
    public void NullCallDetectorBackend_AlwaysReturnsNull()
    {
        new NullCallDetectorBackend().DetectAsync().Result.Should().BeNull();
    }
}
