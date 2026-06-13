using Coach.Core.Config;

namespace Coach.App.Services;

public static class CrashLogger
{
    public static void Log(Exception exception, string context = "startup")
    {
        try
        {
            var dir = SettingsProvider.AppSupportDir;
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, "coach-crash.log");
            var text = $"""
                [{DateTimeOffset.Now:O}] {context}
                {exception}
                ---
                """;
            File.AppendAllText(path, text);
        }
        catch
        {
            // Last resort — stderr only.
            Console.Error.WriteLine(exception);
        }
    }
}
