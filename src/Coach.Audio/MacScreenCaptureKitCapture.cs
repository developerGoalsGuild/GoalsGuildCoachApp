using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using NAudio.Wave;

namespace Coach.Audio;

/// <summary>
/// macOS native capture: ScreenCaptureKit system audio (helper process) + microphone.
/// Falls back to BlackHole composite when the helper is unavailable.
/// </summary>
[ExcludeFromCodeCoverage]
public sealed class MacScreenCaptureKitCapture : IAudioCapture
{
    private readonly int _sampleRate;
    private readonly CompositeAudioCapture _composite;
    private Process? _helper;
    private Task? _readerTask;
    private CancellationTokenSource? _readerCts;
    private PortAudioMicInput? _mic;
    private MacCompositeCapture? _fallback;

    public MacScreenCaptureKitCapture(int sampleRate = 16000)
    {
        _sampleRate = sampleRate;
        _composite = new CompositeAudioCapture(sampleRate, "mac-sck");
    }

    public bool IsRunning => _composite.IsRunning;

    public static bool IsAvailable() =>
        OperatingSystem.IsMacOS() && SckHelperLocator.IsSupported() && SckHelperLocator.ResolveHelperPath() is not null;

    public async Task<bool> StartAsync(ChannelWriter<AudioFrame> writer, CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsMacOS())
            return false;

        var helperPath = SckHelperLocator.ResolveHelperPath();
        if (helperPath is null)
            return await StartFallbackAsync(writer, cancellationToken).ConfigureAwait(false);

        if (!await _composite.StartAsync(writer, cancellationToken).ConfigureAwait(false))
            return false;

        try
        {
            _helper = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = helperPath,
                    Arguments = _sampleRate.ToString(),
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                },
                EnableRaisingEvents = true
            };
            _helper.Start();
            _helper.BeginErrorReadLine();

            _readerCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _readerTask = Task.Run(() => ReadHelperLoopAsync(_helper.StandardOutput.BaseStream, _readerCts.Token), _readerCts.Token);

            _mic = new PortAudioMicInput();
            if (!_mic.Start(_sampleRate, _composite.PushMic))
            {
                await StopAsync().ConfigureAwait(false);
                return await StartFallbackAsync(writer, cancellationToken).ConfigureAwait(false);
            }

            return true;
        }
        catch
        {
            await StopAsync().ConfigureAwait(false);
            return await StartFallbackAsync(writer, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<bool> StartFallbackAsync(ChannelWriter<AudioFrame> writer, CancellationToken cancellationToken)
    {
        _fallback = new MacCompositeCapture(_sampleRate, AudioDeviceHelper.ResolveSystemDeviceIndex(null, "BlackHole 2ch"));
        return await _fallback.StartAsync(writer, cancellationToken).ConfigureAwait(false);
    }

    private async Task ReadHelperLoopAsync(Stream stream, CancellationToken cancellationToken)
    {
        var header = new byte[4];
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                if (!await ReadExactAsync(stream, header, cancellationToken).ConfigureAwait(false))
                    break;

                var count = BitConverter.ToUInt32(header, 0);
                if (count == 0 || count > 48000)
                    continue;

                var payload = new byte[count * sizeof(float)];
                if (!await ReadExactAsync(stream, payload, cancellationToken).ConfigureAwait(false))
                    break;

                var samples = new float[count];
                Buffer.BlockCopy(payload, 0, samples, 0, payload.Length);
                _composite.PushSystem(samples);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (IOException)
        {
        }
    }

    private static async Task<bool> ReadExactAsync(Stream stream, byte[] buffer, CancellationToken cancellationToken)
    {
        var offset = 0;
        while (offset < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(offset, buffer.Length - offset), cancellationToken)
                .ConfigureAwait(false);
            if (read <= 0)
                return false;
            offset += read;
        }

        return true;
    }

    public async Task StopAsync()
    {
        _readerCts?.Cancel();
        if (_readerTask is not null)
        {
            try
            {
                await _readerTask.WaitAsync(TimeSpan.FromSeconds(3)).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
            }
            catch (OperationCanceledException)
            {
            }
        }

        _readerCts?.Dispose();
        _readerCts = null;
        _readerTask = null;

        if (_mic is not null)
        {
            _mic.Dispose();
            _mic = null;
        }

        if (_helper is not null)
        {
            try
            {
                if (!_helper.HasExited)
                    _helper.Kill(entireProcessTree: true);
            }
            catch { }

            _helper.Dispose();
            _helper = null;
        }

        await _composite.StopAsync().ConfigureAwait(false);

        if (_fallback is not null)
        {
            await _fallback.StopAsync().ConfigureAwait(false);
            _fallback = null;
        }
    }
}
