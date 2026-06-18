using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace Coach.App.Services;

public static class DesktopShell
{
    public static void OpenFolder(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
            return;

        try
        {
            if (OperatingSystem.IsWindows())
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = path,
                    UseShellExecute = true
                });
                return;
            }

            if (OperatingSystem.IsMacOS())
            {
                System.Diagnostics.Process.Start("open", path);
                return;
            }

            System.Diagnostics.Process.Start("xdg-open", path);
        }
        catch
        {
        }
    }

    public static async Task<string?> PickOpenFileAsync(
        Visual? visual,
        string title = "Select file",
        params string[] patterns)
    {
        if (visual is null)
            return null;

        var topLevel = TopLevel.GetTopLevel(visual);
        if (topLevel?.StorageProvider is not { } storage)
            return null;

        var filters = patterns.Length > 0
            ? new List<FilePickerFileType>
            {
                new(title)
                {
                    Patterns = patterns
                }
            }
            : null;

        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            FileTypeFilter = filters
        });

        var file = files.FirstOrDefault();
        if (file is null)
            return null;

        var local = file.TryGetLocalPath();
        return string.IsNullOrWhiteSpace(local) ? file.Path.LocalPath : local;
    }

    public static async Task<string?> PickSaveFileAsync(
        Visual? visual,
        string title,
        string defaultName,
        params string[] patterns)
    {
        if (visual is null)
            return null;

        var topLevel = TopLevel.GetTopLevel(visual);
        if (topLevel?.StorageProvider is not { } storage)
            return null;

        var filters = patterns.Length > 0
            ? new List<FilePickerFileType>
            {
                new(title)
                {
                    Patterns = patterns
                }
            }
            : null;

        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = defaultName,
            FileTypeChoices = filters
        });

        if (file is null)
            return null;

        var local = file.TryGetLocalPath();
        return string.IsNullOrWhiteSpace(local) ? file.Path.LocalPath : local;
    }
}
