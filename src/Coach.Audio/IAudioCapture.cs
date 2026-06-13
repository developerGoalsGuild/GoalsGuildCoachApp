using System.Threading.Channels;

namespace Coach.Audio;

public sealed class AudioFrame
{
    public required float[] Samples { get; init; }
    public int Channels { get; init; } = 1;
    public int SampleRate { get; init; } = 16000;
    public int FrameCount => Channels > 0 ? Samples.Length / Channels : 0;
}

public interface IAudioCapture
{
    Task<bool> StartAsync(ChannelWriter<AudioFrame> writer, CancellationToken cancellationToken = default);
    Task StopAsync();
    bool IsRunning { get; }
}

public static class AudioCaptureConstants
{
    public const int ChunkFrames = 1600;
}
