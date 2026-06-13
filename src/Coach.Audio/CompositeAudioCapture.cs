using System.Threading.Channels;

namespace Coach.Audio;

public class CompositeAudioCapture : IAudioCapture
{
    private readonly int _sampleRate;
    private readonly string _label;
    private readonly SampleRing _systemRing = new();
    private readonly SampleRing _micRing = new();
    private readonly object _lock = new();
    private ChannelWriter<AudioFrame>? _writer;
    private CancellationTokenSource? _cts;
    private Task? _mixerTask;
    private bool _running;

    public CompositeAudioCapture(int sampleRate = 16000, string label = "composite")
    {
        _sampleRate = sampleRate;
        _label = label;
    }

    public bool IsRunning => _running;

    public Action<float[]> PushSystem => PushSystemSamples;
    public Action<float[]> PushMic => PushMicSamples;

    public Task<bool> StartAsync(ChannelWriter<AudioFrame> writer, CancellationToken cancellationToken = default)
    {
        _writer = writer;
        _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _running = true;
        _mixerTask = Task.Run(() => MixLoopAsync(_cts.Token), _cts.Token);
        return Task.FromResult(true);
    }

    public async Task StopAsync()
    {
        _running = false;
        if (_cts is not null)
        {
            await _cts.CancelAsync();
            if (_mixerTask is not null)
            {
                try
                {
                    await _mixerTask;
                }
                catch (OperationCanceledException)
                {
                }
            }

            _cts.Dispose();
            _cts = null;
        }

        lock (_lock)
        {
            _systemRing.Clear();
            _micRing.Clear();
        }
    }

    public void PushSystemSamples(float[] samples)
    {
        lock (_lock)
        {
            _systemRing.Extend(AudioMath.Clamp(samples));
        }
    }

    public void PushMicSamples(float[] samples)
    {
        lock (_lock)
        {
            _micRing.Extend(AudioMath.Clamp(samples));
        }
    }

    private async Task MixLoopAsync(CancellationToken cancellationToken)
    {
        var silence = new float[AudioCaptureConstants.ChunkFrames];
        var delay = TimeSpan.FromSeconds(AudioCaptureConstants.ChunkFrames / (double)_sampleRate);

        while (!cancellationToken.IsCancellationRequested)
        {
            float[] sysChunk;
            float[] micChunk;
            lock (_lock)
            {
                sysChunk = _systemRing.Take(AudioCaptureConstants.ChunkFrames) ?? silence;
                micChunk = _micRing.Take(AudioCaptureConstants.ChunkFrames) ?? silence;
            }

            var frames = Math.Min(sysChunk.Length, micChunk.Length);
            var stereo = new float[frames * 2];
            for (var i = 0; i < frames; i++)
            {
                stereo[i * 2] = sysChunk[i];
                stereo[i * 2 + 1] = micChunk[i];
            }

            if (_writer is not null)
            {
                var frame = new AudioFrame
                {
                    Samples = stereo,
                    Channels = 2,
                    SampleRate = _sampleRate
                };

                if (!_writer.TryWrite(frame))
                {
                    await _writer.WriteAsync(frame, cancellationToken);
                }
            }

            await Task.Delay(delay, cancellationToken);
        }
    }
}
