using Avalonia;
using Avalonia.Controls;
using Coach.App.DeepLink;
using Coach.Core;
using Coach.Core.Config;

namespace Coach.App;

internal static class Program
{
    private static SingleInstanceLock? _instanceLock;

    [STAThread]
    public static void Main(string[] args)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex)
                Services.CrashLogger.Log(ex, "AppDomain.UnhandledException");
        };

        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Services.CrashLogger.Log(e.Exception, "TaskScheduler.UnobservedTaskException");
            e.SetObserved();
        };

        try
        {
            var settings = SettingsProvider.GetSettings();
            settings.EnsureDirs();

            var activation = FindActivationPayload(args);
            if (!SingleInstanceLock.TryAcquire(settings.DataDir, out _instanceLock))
            {
                if (activation is not null)
                    WriteActivationRelay(settings.DataDir, activation);
                return;
            }

            BuildAvaloniaApp()
                .StartWithClassicDesktopLifetime(args, shutdownMode: ShutdownMode.OnMainWindowClose);
        }
        catch (Exception ex)
        {
            Services.CrashLogger.Log(ex, "Main");
            throw;
        }
        finally
        {
            _instanceLock?.Dispose();
            _instanceLock = null;
        }
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont()
            .LogToTrace();

    private static Dictionary<string, string>? FindActivationPayload(IEnumerable<string> args)
    {
        foreach (var arg in args)
        {
            var payload = DeepLinkHandler.ParseActivationUrl(arg);
            if (payload is not null)
                return payload;
        }

        return null;
    }

    private static void WriteActivationRelay(string dataDir, Dictionary<string, string> payload)
    {
        try
        {
            Directory.CreateDirectory(dataDir);
            var path = Path.Combine(dataDir, "pending_activation.json");
            File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(payload));
        }
        catch
        {
        }
    }
}
