namespace Coach.Audio;

public enum AudioCaptureMode
{
    Native,
    Virtual,
    MicOnly,
    Auto
}

public enum CaptureSource
{
    Native,
    Virtual,
    Mic,
    Demo
}

public sealed class AudioCaptureSettings
{
    public AudioCaptureMode AudioCaptureMode { get; set; } = AudioCaptureMode.Native;
    public int SampleRate { get; set; } = 16000;
    public string AggregateDeviceName { get; set; } = "";
    public string BlackholeDeviceName { get; set; } = "BlackHole 2ch";
    public bool AppStoreEdition { get; set; }
}

public sealed class CaptureSelection
{
    public required IAudioCapture Capture { get; init; }
    public required CaptureSource Source { get; init; }
    public bool MicOnlyMode { get; init; }
    public int ChannelCount { get; init; } = 2;

    public bool IsDemo => Source == CaptureSource.Demo;
}

public static class AudioCaptureFactory
{
    public static CaptureSelection Create(AudioCaptureSettings settings, Func<IAudioCapture?>? tryNative = null)
    {
        var mode = NormalizeMode(settings.AudioCaptureMode);
        tryNative ??= () => NativeCaptureFactory.TryCreateNative(settings.SampleRate);

        if (DevTestAudio.ResolvePath() is { } testAudioPath &&
            (DevTestAudio.DevReplayEnabled() || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("GOALSGUILD_TEST_AUDIO"))))
        {
            return new CaptureSelection
            {
                Capture = new WavFileCapture(testAudioPath, settings.SampleRate),
                Source = CaptureSource.Demo,
                MicOnlyMode = true,
                ChannelCount = 1
            };
        }

        if (IsNativeAllowed(mode, settings.AppStoreEdition))
        {
            var native = tryNative();
            if (native is not null)
            {
                return new CaptureSelection
                {
                    Capture = native,
                    Source = CaptureSource.Native,
                    MicOnlyMode = false,
                    ChannelCount = 2
                };
            }
        }

        if (IsVirtualAllowed(mode, settings.AppStoreEdition))
        {
            var virtualCapture = TryVirtualCapture(settings);
            if (virtualCapture is not null)
            {
                return new CaptureSelection
                {
                    Capture = virtualCapture,
                    Source = CaptureSource.Virtual,
                    MicOnlyMode = false,
                    ChannelCount = 2
                };
            }
        }

        if (IsMicAllowed(mode, settings.AppStoreEdition))
        {
            var mic = new MicOnlyCapture(settings.SampleRate);
            return new CaptureSelection
            {
                Capture = mic,
                Source = CaptureSource.Mic,
                MicOnlyMode = true,
                ChannelCount = 1
            };
        }

        return new CaptureSelection
        {
            Capture = new MockAudioCapture(settings.SampleRate),
            Source = CaptureSource.Demo,
            MicOnlyMode = settings.AppStoreEdition,
            ChannelCount = 1
        };
    }

    private static AudioCaptureMode NormalizeMode(AudioCaptureMode mode) => mode;

    private static bool IsNativeAllowed(AudioCaptureMode mode, bool appStore) =>
        mode is AudioCaptureMode.Native or AudioCaptureMode.Auto || appStore;

    private static bool IsVirtualAllowed(AudioCaptureMode mode, bool appStore) =>
        !appStore && mode is AudioCaptureMode.Virtual or AudioCaptureMode.Auto;

    private static bool IsMicAllowed(AudioCaptureMode mode, bool appStore) =>
        mode is AudioCaptureMode.MicOnly or AudioCaptureMode.Auto || appStore;

    private static IAudioCapture? TryVirtualCapture(AudioCaptureSettings settings)
    {
        if (OperatingSystem.IsMacOS())
        {
            var systemDevice = AudioDeviceHelper.ResolveSystemDeviceIndex(
                settings.AggregateDeviceName,
                settings.BlackholeDeviceName);
            if (systemDevice is null)
                return null;

            return new MacCompositeCapture(settings.SampleRate, systemDevice);
        }

        if (OperatingSystem.IsWindows())
        {
            return NativeCaptureFactory.TryCreateNative(settings.SampleRate);
        }

        return null;
    }
}
