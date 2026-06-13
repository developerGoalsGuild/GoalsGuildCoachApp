using Coach.Core.Config;
using Coach.Licensing;

namespace Coach.Licensing.Tests;

public class LicenseExpiryTests
{
    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("not-a-date", false)]
    public void IsExpiredAt_HandlesEmptyAndInvalid(string? value, bool expected)
    {
        Assert.Equal(expected, LicenseExpiry.IsExpiredAt(value));
    }

    [Fact]
    public void IsExpiredAt_ReturnsTrueForPastTimestamp()
    {
        var past = DateTimeOffset.UtcNow.AddHours(-2).ToString("O");
        Assert.True(LicenseExpiry.IsExpiredAt(past));
    }

    [Fact]
    public void IsExpiredAt_ReturnsFalseForFutureTimestamp()
    {
        var future = DateTimeOffset.UtcNow.AddHours(2).ToString("O");
        Assert.False(LicenseExpiry.IsExpiredAt(future));
    }

    [Fact]
    public void IsExpiredAt_ParsesZuluSuffix()
    {
        var past = DateTimeOffset.UtcNow.AddMinutes(-5).ToString("yyyy-MM-ddTHH:mm:ssZ");
        Assert.True(LicenseExpiry.IsExpiredAt(past));
    }
}

public class DevModeTests
{
    [Fact]
    public void IsDevMode_ReturnsFalseWhenFlagOff()
    {
        var settings = new Settings { GoalsGuildDevMode = false };
        DevMode.SetPackagedAppBinaryOverrideForTests(false);
        try
        {
            Assert.False(DevMode.IsDevMode(settings));
        }
        finally
        {
            DevMode.SetPackagedAppBinaryOverrideForTests(null);
        }
    }

    [Fact]
    public void IsDevMode_ReturnsFalseForPackagedBinaryEvenWhenFlagOn()
    {
        var settings = new Settings { GoalsGuildDevMode = true };
        DevMode.SetPackagedAppBinaryOverrideForTests(true);
        try
        {
            Assert.False(DevMode.IsDevMode(settings));
        }
        finally
        {
            DevMode.SetPackagedAppBinaryOverrideForTests(null);
        }
    }

    [Fact]
    public void DevLicenseBypassActive_ReturnsTrueForNoLicenseBuild()
    {
        var marker = Path.GetTempFileName();
        BuildFlavor.SetMarkerPathOverrideForTests(marker);
        try
        {
            File.WriteAllText(marker, "1");
            Assert.True(DevMode.DevLicenseBypassActive());
        }
        finally
        {
            BuildFlavor.SetMarkerPathOverrideForTests(null);
            File.Delete(marker);
        }
    }
}

public class LicenseStoreTests
{
    [Fact]
    public void TrialUsed_ParsesStringFalseFromJsonState()
    {
        var (dir, _, store, _) = TempLicensePaths.Create();
        try
        {
            File.WriteAllText(
                Path.Combine(dir, "license_state.json"),
                "{\"trial_used\":\"False\"}");
            Assert.False(store.IsTrialUsed());
        }
        finally
        {
            TempLicensePaths.Cleanup(dir);
        }
    }

    [Fact]
    public void SaveValidationArtifacts_PersistsSecretsAndBundle()
    {
        var (dir, _, store, secrets) = TempLicensePaths.Create();
        try
        {
            store.SaveValidationArtifacts("token", "bundle", "cache", "2099-01-01T00:00:00Z");
            Assert.Equal("token", secrets.GetSecret("GOALSGUILD_LICENSE_SESSION_TOKEN"));
            Assert.Equal("cache", secrets.GetSecret("GOALSGUILD_LICENSE_CACHE_BLOB"));
            Assert.Equal("bundle", store.GetPromptBundle());
            Assert.Equal("2099-01-01T00:00:00Z", store.GetExpiresAt());
        }
        finally
        {
            TempLicensePaths.Cleanup(dir);
        }
    }
}
