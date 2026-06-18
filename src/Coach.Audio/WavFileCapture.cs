using System.Threading.Channels;

namespace Coach.Audio;

/// <summary>
/// Replays a WAV file into the audio pipeline at real-time speed (for dev / test sessions).
/// </summary>
public sealed class WavFileCapture : IAudioCapture
{
    private readonly string _wavPath;
    private readonly int _sampleRate;
    private CancellationTokenSource? _cts;
    private Task? _task;

    public WavFileCapture(string wavPath, int sampleRate = 16000)
    {
        _wavPath = wavPath;
        _sampleRate = sampleRate;
    }

    public bool IsRunning => _cts is not null && !_cts.IsCancellationRequested;

    public Task<bool> StartAsync(ChannelWriter<AudioFrame> writer, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_wavPath))
            return Task.FromResult(false);

        var mono = WavSampleReader.ReadMono(_wavPath, _sampleRate);
        if (mono.Length == 0)
            return Task.FromResult(false);

        _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _task = Task.Run(() => ReplayAsync(mono, writer, _sampleRate, _cts.Token), _cts.Token);
        return Task.FromResult(true);
    }

    public async Task StopAsync()
    {
        if (_cts is null)
            return;

        await _cts.CancelAsync();
        if (_task is not null)
        {
            try
            {
                await _task;
            }
            catch (OperationCanceledException)
            {
            }
        }

        _cts.Dispose();
        _cts = null;
        _task = null;
    }

    private static async Task ReplayAsync(float[] mono, ChannelWriter<AudioFrame> writer, int sampleRate, CancellationToken cancellationToken)
    {
        var chunkSize = AudioCaptureConstants.ChunkFrames;
        var delayMs = (int)Math.Max(20, 1000.0 * chunkSize / sampleRate);

        for (var offset = 0; offset < mono.Length && !cancellationToken.IsCancellationRequested; offset += chunkSize)
        {
            var length = Math.Min(chunkSize, mono.Length - offset);
            var chunk = new float[length];
            Array.Copy(mono, offset, chunk, 0, length);

            var frame = new AudioFrame
            {
                Samples = chunk,
                Channels = 1,
                SampleRate = sampleRate
            };

            if (!writer.TryWrite(frame))
                await writer.WriteAsync(frame, cancellationToken);

            await Task.Delay(delayMs, cancellationToken);
        }
    }
}
