namespace Coach.Core.Tests;

internal static class TestEnvironment
{
    public static string CreateTempDirectory(string prefix = "coach-core-test")
    {
        var path = Path.Combine(Path.GetTempPath(), prefix + "-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }
}
