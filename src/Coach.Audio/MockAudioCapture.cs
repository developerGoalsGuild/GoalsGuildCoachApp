namespace Coach.Audio;

public sealed class MockAudioCapture : IAudioCapture
{
    private readonly int _sampleRate;
    private CancellationTokenSource? _cts;
    private Task? _task;

    public MockAudioCapture(int sampleRate = 16000)
    {
        _sampleRate = sampleRate;
    }

    public bool IsRunning => _cts is not null && !_cts.IsCancellationRequested;

    public Task<bool> StartAsync(ChannelWriter<AudioFrame> writer, CancellationToken cancellationToken = default)
    {
        _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _task = Task.Run(() => GenerateSilenceAsync(writer, _cts.Token), _cts.Token);
        return Task.FromResult(true);
    }

    public async Task StopAsync()
    {
        if (_cts is null)
        {
            return;
        }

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
    }

    private async Task GenerateSilenceAsync(ChannelWriter<AudioFrame> writer, CancellationToken cancellationToken)
    {
        var chunk = new float[AudioCaptureConstants.ChunkFrames];
        while (!cancellationToken.IsCancellationRequested)
        {
            var frame = new AudioFrame
            {
                Samples = chunk,
                Channels = 1,
                SampleRate = _sampleRate
            };

            if (!writer.TryWrite(frame))
            {
                await writer.WriteAsync(frame, cancellationToken);
            }

            await Task.Delay(100, cancellationToken);
        }
    }
}
