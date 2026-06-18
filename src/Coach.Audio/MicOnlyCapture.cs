using NAudio.Wave;

namespace Coach.Audio;

public sealed class MicOnlyCapture : IAudioCapture
{
    private readonly int _sampleRate;
    private readonly int _channels;
    private readonly int? _deviceNumber;
    private WaveInEvent? _waveIn;
    private PortAudioMicInput? _portAudioMic;
    private ChannelWriter<AudioFrame>? _writer;
    private bool _running;

    public MicOnlyCapture(int sampleRate = 16000, int channels = 1, int? deviceNumber = null)
    {
        _sampleRate = sampleRate;
        _channels = Math.Max(1, channels);
        _deviceNumber = deviceNumber;
    }

    public bool IsRunning => _running && (_waveIn is not null || _portAudioMic is not null);

    public Task<bool> StartAsync(ChannelWriter<AudioFrame> writer, CancellationToken cancellationToken = default)
    {
        if (PortAudioMicInput.IsSupported)
            return StartPortAudioAsync(writer);

        return StartWaveInAsync(writer);
    }

    private Task<bool> StartPortAudioAsync(ChannelWriter<AudioFrame> writer)
    {
        try
        {
            _writer = writer;
            _portAudioMic = new PortAudioMicInput();
            if (!_portAudioMic.Start(_sampleRate, OnPortAudioSamples, _deviceNumber))
            {
                _portAudioMic.Dispose();
                _portAudioMic = null;
                _running = false;
                return Task.FromResult(false);
            }

            _running = true;
            return Task.FromResult(true);
        }
        catch
        {
            _running = false;
            return Task.FromResult(false);
        }
    }

    private Task<bool> StartWaveInAsync(ChannelWriter<AudioFrame> writer)
    {
        try
        {
            _writer = writer;
            _waveIn = new WaveInEvent
            {
                WaveFormat = new WaveFormat(_sampleRate, _channels),
                BufferMilliseconds = 100,
                NumberOfBuffers = 3
            };

            if (_deviceNumber.HasValue)
                _waveIn.DeviceNumber = _deviceNumber.Value;

            _waveIn.DataAvailable += OnDataAvailable;
            _waveIn.StartRecording();
            _running = true;
            return Task.FromResult(true);
        }
        catch
        {
            _running = false;
            return Task.FromResult(false);
        }
    }

    public Task StopAsync()
    {
        _running = false;

        if (_portAudioMic is not null)
        {
            _portAudioMic.Dispose();
            _portAudioMic = null;
        }

        if (_waveIn is not null)
        {
            _waveIn.DataAvailable -= OnDataAvailable;
            _waveIn.StopRecording();
            _waveIn.Dispose();
            _waveIn = null;
        }

        return Task.CompletedTask;
    }

    private void OnPortAudioSamples(float[] samples)
    {
        if (_writer is null || samples.Length == 0)
            return;

        var frame = new AudioFrame
        {
            Samples = samples,
            Channels = 1,
            SampleRate = _sampleRate
        };

        _writer.TryWrite(frame);
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (_writer is null || e.BytesRecorded == 0)
            return;

        var sampleCount = e.BytesRecorded / sizeof(short);
        var samples = new float[sampleCount];
        for (var i = 0; i < sampleCount; i++)
        {
            var sample = BitConverter.ToInt16(e.Buffer, i * sizeof(short));
            samples[i] = sample / 32768f;
        }

        var frame = new AudioFrame
        {
            Samples = samples,
            Channels = _channels,
            SampleRate = _sampleRate
        };

        _writer.TryWrite(frame);
    }
}
