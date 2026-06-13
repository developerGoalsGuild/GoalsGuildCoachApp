using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using Coach.Core.Core;

namespace Coach.Audio;

public interface ICallDetectorBackend
{
    Task<CallSource?> DetectAsync(CancellationToken cancellationToken = default);
}

public sealed class NullCallDetectorBackend : ICallDetectorBackend
{
    public Task<CallSource?> DetectAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<CallSource?>(null);
}

public sealed class CallDetector
{
    private static readonly Regex MeetUrlPattern = new(
        @"meet\.google\.com/[a-z]{3}-[a-z]{4}-[a-z]{3}",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private readonly ICallDetectorBackend _backend;
    private readonly TimeSpan _pollInterval;
    private CancellationTokenSource? _cts;
    private Task? _task;
    private CallSource? _currentSource;

    public CallDetector(ICallDetectorBackend? backend = null, double pollIntervalSeconds = 2.0)
    {
        _backend = backend ?? CreatePlatformBackend();
        _pollInterval = TimeSpan.FromSeconds(pollIntervalSeconds);
    }

    public event Action<CallSource>? Detected;
    public event Action? Ended;

    public bool IsInCall => _currentSource is not null;
    public CallSource? CurrentSource => _currentSource;

    public void Start(CancellationToken cancellationToken = default)
    {
        _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _task = Task.Run(() => RunAsync(_cts.Token), _cts.Token);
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

    public void ForceDetect(CallSource source)
    {
        if (_currentSource is null)
        {
            _currentSource = source;
            Detected?.Invoke(source);
        }
    }

    public void ForceEnd()
    {
        if (_currentSource is not null)
        {
            _currentSource = null;
            Ended?.Invoke();
        }
    }

    public static bool IsMeetUrl(string url) =>
        !string.IsNullOrWhiteSpace(url) && MeetUrlPattern.IsMatch(url);

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                var source = await _backend.DetectAsync(cancellationToken);
                if (source is not null && _currentSource is null)
                {
                    _currentSource = source;
                    Detected?.Invoke(source.Value);
                }
                else if (source is not null && source != _currentSource)
                {
                    _currentSource = source;
                    Detected?.Invoke(source.Value);
                }
                else if (source is null && _currentSource is not null)
                {
                    _currentSource = null;
                    Ended?.Invoke();
                }
            }
            catch
            {
                // Polling is best-effort.
            }

            await Task.Delay(_pollInterval, cancellationToken);
        }
    }

    private static ICallDetectorBackend CreatePlatformBackend()
    {
        if (OperatingSystem.IsMacOS())
        {
            return new MacCallDetectorBackend();
        }

        if (OperatingSystem.IsWindows())
        {
            return new WindowsCallDetectorBackend();
        }

        return new NullCallDetectorBackend();
    }
}

internal sealed class MacCallDetectorBackend : ICallDetectorBackend
{
    public Task<CallSource?> DetectAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<CallSource?>(null);
}

[ExcludeFromCodeCoverage]
internal sealed class WindowsCallDetectorBackend : ICallDetectorBackend
{
    public Task<CallSource?> DetectAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<CallSource?>(null);
}
