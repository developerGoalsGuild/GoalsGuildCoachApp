using System.Diagnostics.CodeAnalysis;

namespace Coach.Audio;

/// <summary>
/// macOS capture: default microphone + optional BlackHole/aggregate device for system audio.
/// </summary>
[ExcludeFromCodeCoverage]
public sealed class MacCompositeCapture : IAudioCapture
{
    private readonly CompositeAudioCapture _composite;
    private readonly int _sampleRate;
    private readonly int? _systemDeviceIndex;
    private PortAudioMicInput? _mic;
    private PortAudioMicInput? _system;

    public MacCompositeCapture(int sampleRate = 16000, int? systemDeviceIndex = null)
    {
        _sampleRate = sampleRate;
        _systemDeviceIndex = systemDeviceIndex;
        _composite = new CompositeAudioCapture(sampleRate, "mac-composite");
    }

    public bool IsRunning => _composite.IsRunning;

    public async Task<bool> StartAsync(ChannelWriter<AudioFrame> writer, CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsMacOS())
            return false;

        if (!await _composite.StartAsync(writer, cancellationToken).ConfigureAwait(false))
            return false;

        try
        {
            _mic = new PortAudioMicInput();
            if (!_mic.Start(_sampleRate, _composite.PushMic))
            {
                await StopAsync().ConfigureAwait(false);
                return false;
            }

            if (_systemDeviceIndex is not null)
            {
                _system = new PortAudioMicInput();
                if (!_system.Start(_sampleRate, PushSystemSamples, _systemDeviceIndex.Value))
                {
                    await StopAsync().ConfigureAwait(false);
                    return false;
                }
            }

            return true;
        }
        catch
        {
            await StopAsync().ConfigureAwait(false);
            return false;
        }
    }

    private void PushSystemSamples(float[] samples)
    {
        _composite.PushSystem(samples);
    }

    public async Task StopAsync()
    {
        if (_mic is not null)
        {
            _mic.Dispose();
            _mic = null;
        }

        if (_system is not null)
        {
            _system.Dispose();
            _system = null;
        }

        await _composite.StopAsync().ConfigureAwait(false);
    }
}
