namespace Coach.Licensing;

public static class BuildFlavor
{
    public const string NoLicenseBranch = "build/no-license";
    public const string NoLicenseArtifactTag = "NO-LICENSE";
    public const string NoLicenseAppName = "GoalsGuildCoach-NO-LICENSE";
    public const string NoLicenseDisplayName = "GoalsGuild Coach (NO LICENSE)";

    private static Func<string>? _markerPathOverride;

    internal static void SetMarkerPathOverrideForTests(string? path) => _markerPathOverride = path is null ? null : () => path;

    public static bool IsNoLicenseBuild()
    {
        var markerPath = _markerPathOverride?.Invoke() ?? Path.Combine(AppContext.BaseDirectory, "_no_license_build");
        return File.Exists(markerPath);
    }
}
