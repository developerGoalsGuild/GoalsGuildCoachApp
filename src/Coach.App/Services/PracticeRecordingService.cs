using Coach.Audio;
using NAudio.Wave;

namespace Coach.App.Services;

public sealed class PracticeRecordingService : IDisposable
{
    private readonly int _sampleRate;
    private WaveInEvent? _waveIn;
    private PortAudioMicInput? _portAudioMic;
    private WaveFileWriter? _writer;
    private string? _path;
    private DateTime _startedUtc;

    public PracticeRecordingService(int sampleRate = 16000)
    {
        _sampleRate = sampleRate;
    }

    public bool IsRecording => _waveIn is not null || _portAudioMic is not null;

    public void Start()
    {
        Stop();
        _path = Path.Combine(Path.GetTempPath(), $"gg-practice-{Guid.NewGuid():N}.wav");
        _writer = new WaveFileWriter(_path, new WaveFormat(_sampleRate, 1));
        _startedUtc = DateTime.UtcNow;

        if (PortAudioMicInput.IsSupported)
        {
            _portAudioMic = new PortAudioMicInput();
            if (!_portAudioMic.Start(_sampleRate, WritePortAudioSamples))
            {
                _portAudioMic.Dispose();
                _portAudioMic = null;
                throw new InvalidOperationException("Microphone capture failed.");
            }

            return;
        }

        _waveIn = new WaveInEvent
        {
            WaveFormat = new WaveFormat(_sampleRate, 1),
            BufferMilliseconds = 100
        };
        _waveIn.DataAvailable += (_, e) => _writer?.Write(e.Buffer, 0, e.BytesRecorded);
        _waveIn.StartRecording();
    }

    public (string Path, double DurationSecs) Stop()
    {
        if (_path is null || (_waveIn is null && _portAudioMic is null))
            return (string.Empty, 0);

        if (_portAudioMic is not null)
        {
            _portAudioMic.Dispose();
            _portAudioMic = null;
        }

        if (_waveIn is not null)
        {
            _waveIn.StopRecording();
            _waveIn.Dispose();
            _waveIn = null;
        }

        _writer?.Dispose();
        _writer = null;

        var duration = (DateTime.UtcNow - _startedUtc).TotalSeconds;
        var path = _path;
        _path = null;
        return (path, duration);
    }

    public void Dispose() => Stop();

    private void WritePortAudioSamples(float[] samples)
    {
        if (_writer is null || samples.Length == 0)
            return;

        var buffer = new byte[samples.Length * sizeof(short)];
        for (var i = 0; i < samples.Length; i++)
        {
            var clamped = Math.Clamp(samples[i], -1f, 1f);
            var pcm = (short)(clamped * short.MaxValue);
            BitConverter.TryWriteBytes(buffer.AsSpan(i * sizeof(short)), pcm);
        }

        _writer.Write(buffer, 0, buffer.Length);
    }
}
