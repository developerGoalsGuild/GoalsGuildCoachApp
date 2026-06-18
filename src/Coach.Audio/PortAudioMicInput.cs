using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using PortAudioSharp;

namespace Coach.Audio;

/// <summary>
/// Cross-platform microphone input via PortAudio (macOS/Linux). NAudio WaveIn is Windows-only.
/// </summary>
[ExcludeFromCodeCoverage]
public sealed class PortAudioMicInput : IDisposable
{
    private PortAudioSharp.Stream? _stream;
    private PortAudioSharp.Stream.Callback? _callback;
    private Action<float[]>? _onSamples;
    private bool _running;

    public static bool IsSupported =>
        OperatingSystem.IsMacOS() || OperatingSystem.IsLinux();

    public bool Start(int sampleRate, Action<float[]> onSamples, int? deviceIndex = null)
    {
        if (!IsSupported)
            return false;

        _onSamples = onSamples;
        PortAudioRuntime.EnsureInitialized();

        var device = deviceIndex ?? PortAudio.DefaultInputDevice;
        if (device == PortAudio.NoDevice)
        {
            PortAudioRuntime.Release();
            return false;
        }

        var info = PortAudio.GetDeviceInfo(device);
        if (info.maxInputChannels < 1)
        {
            PortAudioRuntime.Release();
            return false;
        }

        var param = new StreamParameters
        {
            device = device,
            channelCount = 1,
            sampleFormat = SampleFormat.Float32,
            suggestedLatency = info.defaultLowInputLatency,
            hostApiSpecificStreamInfo = IntPtr.Zero
        };

        _callback = OnPortAudioCallback;
        _stream = new PortAudioSharp.Stream(
            inParams: param,
            outParams: null,
            sampleRate: sampleRate,
            framesPerBuffer: (uint)Math.Max(256, sampleRate / 20),
            streamFlags: StreamFlags.ClipOff,
            callback: _callback,
            userData: IntPtr.Zero);

        _running = true;
        _stream.Start();
        return true;
    }

    public void Stop()
    {
        _running = false;
        _onSamples = null;

        if (_stream is null)
            return;

        try
        {
            _stream.Stop();
        }
        catch
        {
        }

        try
        {
            _stream.Close();
        }
        catch
        {
        }

        _stream.Dispose();
        _stream = null;
        _callback = null;
        PortAudioRuntime.Release();
    }

    public void Dispose() => Stop();

    private StreamCallbackResult OnPortAudioCallback(
        IntPtr input,
        IntPtr _,
        uint frameCount,
        ref StreamCallbackTimeInfo timeInfo,
        StreamCallbackFlags statusFlags,
        IntPtr userData)
    {
        if (!_running || input == IntPtr.Zero || frameCount == 0 || _onSamples is null)
            return StreamCallbackResult.Continue;

        var samples = new float[frameCount];
        Marshal.Copy(input, samples, 0, (int)frameCount);
        _onSamples(samples);
        return StreamCallbackResult.Continue;
    }
}
