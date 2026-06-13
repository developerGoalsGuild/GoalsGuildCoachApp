using Coach.Audio;
using Coach.Core.Core;

namespace Coach.Audio.Tests;

public class AdditionalAudioTests
{
    [Fact]
    public void Resampler_handles_invalid_rates()
    {
        var input = new float[] { 1f, 2f };
        var output = Resampler.ResampleMono(input, 0, 16000);
        Assert.Equal(input, output);
    }

    [Fact]
    public async Task Native_factory_returns_platform_specific_capture()
    {
        var capture = NativeCaptureFactory.TryCreateNative();
        if (OperatingSystem.IsWindows())
        {
            Assert.IsType<WindowsLoopbackCapture>(capture);
        }
        else if (OperatingSystem.IsMacOS())
        {
            Assert.NotNull(capture);
            Assert.False(await capture!.StartAsync(Channel.CreateBounded<AudioFrame>(1).Writer));
        }
    }

    [Fact]
    public void Virtual_mode_uses_configured_device_name()
    {
        var selection = AudioCaptureFactory.Create(new AudioCaptureSettings
        {
            AudioCaptureMode = AudioCaptureMode.Virtual,
            BlackholeDeviceName = "BlackHole 2ch"
        }, tryNative: () => null);

        Assert.Equal(CaptureSource.Virtual, selection.Source);
    }

    [Fact]
    public async Task CallDetector_detects_via_backend()
    {
        var backend = new ScriptedCallDetectorBackend(CallSource.Teams);
        var detector = new CallDetector(backend, pollIntervalSeconds: 0.01);
        CallSource? detected = null;
        detector.Detected += source => detected = source;
        detector.Start();
        await Task.Delay(100);
        await detector.StopAsync();
        Assert.Equal(CallSource.Teams, detected);
    }
}
