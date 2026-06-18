using System.Collections.Concurrent;
using Coach.App.I18n;

namespace Coach.App.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly ConcurrentQueue<(string Title, string Message)> _pending = new();
    private bool _sessionActive;

    public event Action? StartSessionRequested;
    public event Action? EndSessionRequested;
    public event Action? ShowWindowRequested;
    public event Action? QuitRequested;

    public bool IsAvailable => OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() || OperatingSystem.IsLinux();

    public void SetSessionActive(bool active)
    {
        _sessionActive = active;
    }

    public void Notify(string title, string message)
    {
        _pending.Enqueue((title, message));
        SystemNotificationService.Show(title, message);
    }

    public bool TryDequeueNotification(out string title, out string message)
    {
        if (_pending.TryDequeue(out var item))
        {
            title = item.Title;
            message = item.Message;
            return true;
        }

        title = "";
        message = "";
        return false;
    }

    public string Tooltip => _sessionActive ? Strings.T("tray_tooltip_live") : Strings.T("tray_tooltip_idle");

    public void RequestStart() => StartSessionRequested?.Invoke();
    public void RequestEnd() => EndSessionRequested?.Invoke();
    public void RequestShow() => ShowWindowRequested?.Invoke();
    public void RequestQuit() => QuitRequested?.Invoke();

    public void Dispose()
    {
    }
}
