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
            return;
        }

        if (OperatingSystem.IsMacOS())
        {
            Assert.NotNull(capture);
            Assert.True(
                capture is MacScreenCaptureKitCapture or MacCompositeCapture,
                $"Expected SCK or composite capture, got {capture?.GetType().Name}");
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

        if (AudioDeviceHelper.FindInputDeviceIndex("BlackHole 2ch") is not null)
            Assert.Equal(CaptureSource.Virtual, selection.Source);
        else
            Assert.Equal(CaptureSource.Demo, selection.Source);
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
