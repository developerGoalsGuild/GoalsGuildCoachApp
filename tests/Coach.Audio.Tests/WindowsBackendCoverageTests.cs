using Coach.Audio;
using Coach.Core.Core;
using FluentAssertions;

namespace Coach.Audio.Tests;

public class WindowsBackendCoverageTests
{
    [Fact]
    public void WindowsCallDetectorBackend_ReturnsNull()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var backend = new WindowsCallDetectorBackend();
        backend.DetectAsync().Result.Should().BeNull();
    }

    [Fact]
    public void NativeCaptureFactory_OnWindows_ReturnsLoopbackCapture()
    {
        if (!OperatingSystem.IsWindows())
            return;

        NativeCaptureFactory.TryCreateNative().Should().BeOfType<WindowsLoopbackCapture>();
    }

    [Fact]
    public async Task WindowsLoopbackCapture_ReturnsFalseOnNonWindows()
    {
        if (OperatingSystem.IsWindows())
            return;

        var capture = new WindowsLoopbackCapture();
        (await capture.StartAsync(Channel.CreateBounded<AudioFrame>(1).Writer)).Should().BeFalse();
    }
}
