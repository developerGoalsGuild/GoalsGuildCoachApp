namespace Coach.Audio;

public static class DevTestAudio
{
    public static string? ResolvePath()
    {
        var env = Environment.GetEnvironmentVariable("GOALSGUILD_TEST_AUDIO");
        if (!string.IsNullOrWhiteSpace(env) && File.Exists(env))
            return Path.GetFullPath(env);

        var candidates = new List<string>
        {
            Path.Combine(Directory.GetCurrentDirectory(), "tests", "Coach.Audio.Tests", "TestData", "interview-sample.wav"),
            Path.Combine(AppContext.BaseDirectory, "TestData", "interview-sample.wav")
        };

        try
        {
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            for (var i = 0; i < 6 && dir is not null; i++, dir = dir.Parent)
            {
                candidates.Add(Path.Combine(dir.FullName, "tests", "Coach.Audio.Tests", "TestData", "interview-sample.wav"));
            }
        }
        catch
        {
        }

        foreach (var candidate in candidates)
        {
            if (File.Exists(candidate))
                return Path.GetFullPath(candidate);
        }

        return null;
    }

    public static bool DevReplayEnabled()
    {
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("GOALSGUILD_TEST_AUDIO")))
            return true;

        var dev = Environment.GetEnvironmentVariable("GOALSGUILD_DEV_MODE");
        return dev is not null && dev.Trim().ToLowerInvariant() is "1" or "true" or "yes";
    }
}
