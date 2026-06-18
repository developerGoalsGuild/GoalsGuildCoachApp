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
    private const string MeetScript = """
        tell application "System Events"
            if exists (process "Google Chrome") then
                tell application "Google Chrome"
                    repeat with w in windows
                        repeat with t in tabs of w
                            if URL of t contains "meet.google.com/" then
                                return URL of t
                            end if
                        end repeat
                    end repeat
                end tell
            end if
        end tell
        return ""
        """;

    private const string TeamsScript = """
        try
            tell application "System Events"
                if exists (process "Microsoft Teams") then
                    tell process "Microsoft Teams"
                        set winNames to name of every window
                        repeat with winName in winNames
                            set n to winName as string
                            if n contains "Call" or n contains "Meeting" or n contains "meeting" then
                                return "call"
                            end if
                            if n contains "Reuni" or n contains "Chamada" or n contains "Liga" then
                                return "call"
                            end if
                        end repeat
                    end tell
                end if
            end tell
        end try
        return ""
        """;

    private const string WhatsAppScript = """
        try
            tell application "WhatsApp"
                if running then
                    set winNames to name of every window
                    repeat with winName in winNames
                        set n to winName as string
                        if n contains "Voice call" or n contains "Video call" or n contains "Ongoing call" then
                            return "call"
                        end if
                        if n contains "Chamada de voz" or n contains "Chamada de v" or n contains "liga" then
                            return "call"
                        end if
                    end repeat
                end if
            end tell
        end try
        return ""
        """;

    public async Task<CallSource?> DetectAsync(CancellationToken cancellationToken = default)
    {
        var meetUrl = await AppleScriptRunner.RunAsync(MeetScript, cancellationToken).ConfigureAwait(false);
        if (CallDetector.IsMeetUrl(meetUrl))
            return CallSource.Meet;

        var teams = await AppleScriptRunner.RunAsync(TeamsScript, cancellationToken).ConfigureAwait(false);
        if (teams == "call")
            return CallSource.Teams;

        var whatsapp = await AppleScriptRunner.RunAsync(WhatsAppScript, cancellationToken).ConfigureAwait(false);
        if (whatsapp == "call")
            return CallSource.WhatsApp;

        return null;
    }
}

internal static class AppleScriptRunner
{
    public static async Task<string> RunAsync(string script, CancellationToken cancellationToken = default)
    {
        try
        {
            using var process = new System.Diagnostics.Process
            {
                StartInfo = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "osascript",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };
            process.StartInfo.ArgumentList.Add("-e");
            process.StartInfo.ArgumentList.Add(script);
            process.Start();

            using var registration = cancellationToken.Register(() =>
            {
                try { process.Kill(entireProcessTree: true); } catch { }
            });

            var outputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var completed = await Task.WhenAny(outputTask, Task.Delay(TimeSpan.FromSeconds(3), cancellationToken))
                .ConfigureAwait(false);
            if (completed != outputTask)
            {
                try { process.Kill(entireProcessTree: true); } catch { }
                return string.Empty;
            }

            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            return (await outputTask.ConfigureAwait(false)).Trim();
        }
        catch
        {
            return string.Empty;
        }
    }
}

[ExcludeFromCodeCoverage]
internal sealed class WindowsCallDetectorBackend : ICallDetectorBackend
{
    public Task<CallSource?> DetectAsync(CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
            return Task.FromResult<CallSource?>(null);

        try
        {
            foreach (var proc in System.Diagnostics.Process.GetProcesses())
            {
                using (proc)
                {
                    var title = proc.MainWindowTitle;
                    if (string.IsNullOrWhiteSpace(title))
                        continue;

                    var name = proc.ProcessName.ToLowerInvariant();
                    if (name.Contains("teams", StringComparison.Ordinal) &&
                        (title.Contains("Call", StringComparison.OrdinalIgnoreCase) ||
                         title.Contains("Meeting", StringComparison.OrdinalIgnoreCase) ||
                         title.Contains("Reuni", StringComparison.OrdinalIgnoreCase)))
                        return Task.FromResult<CallSource?>(CallSource.Teams);

                    if (name.Contains("chrome", StringComparison.Ordinal) &&
                        CallDetector.IsMeetUrl(title))
                        return Task.FromResult<CallSource?>(CallSource.Meet);

                    if (name.Contains("whatsapp", StringComparison.Ordinal) &&
                        (title.Contains("Voice call", StringComparison.OrdinalIgnoreCase) ||
                         title.Contains("Video call", StringComparison.OrdinalIgnoreCase) ||
                         title.Contains("Chamada", StringComparison.OrdinalIgnoreCase)))
                        return Task.FromResult<CallSource?>(CallSource.WhatsApp);
                }
            }
        }
        catch
        {
        }

        return Task.FromResult<CallSource?>(null);
    }
}
