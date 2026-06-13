using Coach.Core.Config;
using Coach.Licensing;
using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

internal static class LicensingTestBootstrap
{
    static LicensingTestBootstrap()
    {
        Environment.SetEnvironmentVariable("GOALSGUILD_DEV_MODE", null);
        BuildFlavor.SetMarkerPathOverrideForTests(
            Path.Combine(Path.GetTempPath(), "coach-licensing-tests-no-marker"));
        DevMode.SetPackagedAppBinaryOverrideForTests(false);
        LicenseGuard.SetDevBypassOverrideForTests(null);
    }
}
