using Avalonia.Threading;

namespace Coach.App.Services;

/// <summary>
/// Marshals callbacks onto the Avalonia UI thread (mirrors Qt main-thread rules in wingman/ui/native/).
/// </summary>
public static class UiThread
{
    public static void Post(Action action)
    {
        if (action is null)
            return;

        if (Dispatcher.UIThread.CheckAccess())
            action();
        else
            Dispatcher.UIThread.Post(action);
    }

    public static async Task InvokeAsync(Func<Task> action)
    {
        if (action is null)
            return;

        if (Dispatcher.UIThread.CheckAccess())
            await action().ConfigureAwait(true);
        else
            await Dispatcher.UIThread.InvokeAsync(action).ConfigureAwait(true);
    }
}
