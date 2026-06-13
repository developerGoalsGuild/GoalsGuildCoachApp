using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using NAudio.Wave;

namespace Coach.Audio;

[ExcludeFromCodeCoverage]
public sealed class WindowsLoopbackCapture : IAudioCapture
{
    private readonly CompositeAudioCapture _composite;
    private readonly int _sampleRate;
    private WasapiLoopbackCapture? _loopback;
    private WaveInEvent? _mic;

    public WindowsLoopbackCapture(int sampleRate = 16000)
    {
        _sampleRate = sampleRate;
        _composite = new CompositeAudioCapture(sampleRate, "windows-native");
    }

    public bool IsRunning => _composite.IsRunning;

    public async Task<bool> StartAsync(ChannelWriter<AudioFrame> writer, CancellationToken cancellationToken = default)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return false;
        }

        if (!await _composite.StartAsync(writer, cancellationToken))
        {
            return false;
        }

        try
        {
            _loopback = new WasapiLoopbackCapture();
            _loopback.DataAvailable += (_, e) =>
            {
                var samples = ConvertToMonoFloat(e.Buffer, e.BytesRecorded, _loopback.WaveFormat);
                var resampled = Resampler.ResampleMono(samples, _loopback.WaveFormat.SampleRate, _sampleRate);
                _composite.PushSystem(resampled);
            };
            _loopback.StartRecording();

            _mic = new WaveInEvent
            {
                WaveFormat = new WaveFormat(_sampleRate, 1),
                BufferMilliseconds = 100
            };
            _mic.DataAvailable += (_, e) =>
            {
                var samples = ConvertToMonoFloat(e.Buffer, e.BytesRecorded, _mic.WaveFormat);
                _composite.PushMic(samples);
            };
            _mic.StartRecording();
            return true;
        }
        catch
        {
            await StopAsync();
            return false;
        }
    }

    public async Task StopAsync()
    {
        if (_loopback is not null)
        {
            _loopback.StopRecording();
            _loopback.Dispose();
            _loopback = null;
        }

        if (_mic is not null)
        {
            _mic.StopRecording();
            _mic.Dispose();
            _mic = null;
        }

        await _composite.StopAsync();
    }

    private static float[] ConvertToMonoFloat(byte[] buffer, int bytesRecorded, WaveFormat format)
    {
        var sampleProvider = new RawSourceWaveStream(buffer, 0, bytesRecorded, format).ToSampleProvider();
        var samples = new float[bytesRecorded / (format.BitsPerSample / 8 * format.Channels)];
        sampleProvider.Read(samples, 0, samples.Length);
        return AudioMath.MonoFromBuffer(samples, format.Channels);
    }
}

public static class NativeCaptureFactory
{
    public static IAudioCapture? TryCreateNative(int sampleRate = 16000)
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return new WindowsLoopbackCapture(sampleRate);
        }

        if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            return new MacNativeCaptureStub(sampleRate);
        }

        return null;
    }
}

internal sealed class MacNativeCaptureStub : IAudioCapture
{
    public MacNativeCaptureStub(int sampleRate = 16000)
    {
        _ = sampleRate;
    }

    public bool IsRunning => false;

    public Task<bool> StartAsync(ChannelWriter<AudioFrame> writer, CancellationToken cancellationToken = default)
    {
        _ = writer;
        return Task.FromResult(false);
    }

    public Task StopAsync() => Task.CompletedTask;
}
