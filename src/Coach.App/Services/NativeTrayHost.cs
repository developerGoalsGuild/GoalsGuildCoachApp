using Avalonia.Controls;
using Coach.App.I18n;

namespace Coach.App.Services;

public sealed class NativeTrayHost : IDisposable
{
    private readonly TrayIconService _service;
    private TrayIcon? _trayIcon;
    private Timer? _pollTimer;

    public NativeTrayHost(TrayIconService service)
    {
        _service = service;
    }

    public void Attach()
    {
        if (!_service.IsAvailable)
            return;

        _trayIcon = new TrayIcon
        {
            ToolTipText = _service.Tooltip,
            IsVisible = true,
            Icon = LoadTrayIcon()
        };

        var menu = new NativeMenu();
        menu.Items.Add(CreateItem(Strings.T("tray_show"), _service.RequestShow));
        menu.Items.Add(CreateItem(Strings.T("tray_start"), _service.RequestStart));
        menu.Items.Add(CreateItem(Strings.T("tray_end"), _service.RequestEnd));
        menu.Items.Add(new NativeMenuItemSeparator());
        menu.Items.Add(CreateItem(Strings.T("tray_quit"), _service.RequestQuit));
        _trayIcon.Menu = menu;

        _pollTimer = new Timer(_ => DrainNotifications(), null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2));
    }

    public void Dispose()
    {
        _pollTimer?.Dispose();
        _pollTimer = null;
        if (_trayIcon is not null)
        {
            _trayIcon.IsVisible = false;
            _trayIcon.Dispose();
            _trayIcon = null;
        }
    }

    private void DrainNotifications()
    {
        UiThread.Post(() =>
        {
            if (_trayIcon is null)
                return;

            var hadNotification = false;
            while (_service.TryDequeueNotification(out var title, out var message))
            {
                _trayIcon.ToolTipText = string.IsNullOrWhiteSpace(message) ? title : $"{title}: {message}";
                hadNotification = true;
            }

            if (!hadNotification)
                _trayIcon.ToolTipText = _service.Tooltip;
        });
    }

    private static NativeMenuItem CreateItem(string text, Action action)
    {
        var item = new NativeMenuItem(text);
        item.Click += (_, _) => action();
        return item;
    }

    private static WindowIcon? LoadTrayIcon() => AppAssets.TrayIcon;
}
