using Coach.Core.Utils;
using Coach.Licensing;
using Coach.Core.Config;

namespace Coach.Licensing.Tests;

public class ThresholdCoverageTests
{
    [Fact]
    public void DevMode_ReturnsFalseWhenPackagedBinary()
    {
        Environment.SetEnvironmentVariable("GOALSGUILD_DEV_MODE", "1");
        DevMode.SetPackagedAppBinaryOverrideForTests(true);
        try
        {
            Assert.False(DevMode.IsDevMode(new Settings { GoalsGuildDevMode = true }));
        }
        finally
        {
            DevMode.SetPackagedAppBinaryOverrideForTests(null);
            Environment.SetEnvironmentVariable("GOALSGUILD_DEV_MODE", null);
        }
    }

    [Fact]
    public void DevMode_BypassActive_WithDevFlag()
    {
        Environment.SetEnvironmentVariable("GOALSGUILD_DEV_MODE", "1");
        DevMode.SetPackagedAppBinaryOverrideForTests(false);
        try
        {
            Assert.True(DevMode.DevLicenseBypassActive(new Settings()));
        }
        finally
        {
            DevMode.SetPackagedAppBinaryOverrideForTests(null);
            Environment.SetEnvironmentVariable("GOALSGUILD_DEV_MODE", null);
        }
    }
}
