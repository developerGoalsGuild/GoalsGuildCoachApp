using Coach.Core.Config;
using Coach.Licensing;

namespace Coach.Licensing.Tests;

public class CacheValidationExtendedTests
{
    [Fact]
    public void Verify_AcceptsStringExpirationTimestamp()
    {
        var payload = new Dictionary<string, object?>
        {
            ["license_key"] = "abc",
            ["exp"] = (DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds()).ToString(),
        };

        var blob = CacheValidation.SignCachePayload(payload, "secret");
        Assert.NotNull(CacheValidation.VerifyCachePayload(blob, "secret"));
    }

    [Fact]
    public void Verify_ReturnsNullWhenPayloadInvalidJson()
    {
        var payload = new Dictionary<string, object?> { ["license_key"] = "abc" };
        var blob = CacheValidation.SignCachePayload(payload, "secret");
        var tampered = blob.Replace("payload", "badpayload", StringComparison.Ordinal);
        Assert.Null(CacheValidation.VerifyCachePayload(tampered, "secret"));
    }
}

public class PromptCryptoExtendedTests
{
    [Fact]
    public void DecryptPromptBundle_ThrowsWhenBundleTooShort()
    {
        var key = new byte[32];
        var bundle = "{\"nonce\":\"AAAA\",\"ciphertext\":\"AQ==\",\"aad\":\"\"}";
        Assert.Throws<InvalidOperationException>(() => PromptCrypto.DecryptPromptBundle(bundle, key));
    }
}

public class FileSecretStoreExtendedTests
{
    [Fact]
    public void Load_ReturnsEmptyDictionaryWhenFileMissing()
    {
        var dir = Path.Combine(Path.GetTempPath(), "coach-lic-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            Assert.Equal("", new FileSecretStore(dir).GetSecret("missing"));
        }
        finally
        {
            TempLicensePaths.Cleanup(dir);
        }
    }

    [Fact]
    public void Load_ReturnsEmptyDictionaryWhenFileCorrupt()
    {
        var dir = Path.Combine(Path.GetTempPath(), "coach-lic-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, ".license_secrets.json"), "{not-json");
        try
        {
            Assert.Equal("", new FileSecretStore(dir).GetSecret("missing"));
        }
        finally
        {
            TempLicensePaths.Cleanup(dir);
        }
    }
}

public class MachineIdProviderIoRegTests
{
    [Fact]
    public void GetMachineId_OnDarwinPath_UsesInjectedBase()
    {
        if (!OperatingSystem.IsMacOS())
        {
            return;
        }

        var provider = new MachineIdProvider(() => "serial:uuid", () => "ignored");
        Assert.Equal(64, provider.GetMachineId().Length);
    }

    [Fact]
    public void DefaultProvider_UsesDarwinOverrideWhenConfigured()
    {
        MachineIdProvider.SetDefaultDarwinBaseOverrideForTests(() => "serial:uuid");
        try
        {
            var id = new MachineIdProvider().GetMachineId();
            Assert.Equal(new MachineIdProvider(() => "serial:uuid", () => "x").GetMachineId(), id);
        }
        finally
        {
            MachineIdProvider.SetDefaultDarwinBaseOverrideForTests(null);
        }
    }
}

public class LicenseStoreEdgeCaseTests
{
    [Fact]
    public void GetPromptBundle_ReturnsEmptyWhenMissing()
    {
        var (dir, _, store, _) = TempLicensePaths.Create();
        try
        {
            Assert.Equal("", store.GetPromptBundle());
        }
        finally
        {
            TempLicensePaths.Cleanup(dir);
        }
    }

    [Fact]
    public void IsTrialUsed_ParsesBooleanJsonState()
    {
        var (dir, _, store, _) = TempLicensePaths.Create();
        try
        {
            File.WriteAllText(Path.Combine(dir, "license_state.json"), "{\"trial_used\":true}");
            Assert.True(store.IsTrialUsed());
        }
        finally
        {
            TempLicensePaths.Cleanup(dir);
        }
    }
}

public class DevModeBypassTests
{
    [Fact]
    public void DevLicenseBypassActive_ReturnsTrueInDevSettings()
    {
        DevMode.SetPackagedAppBinaryOverrideForTests(false);
        BuildFlavor.SetMarkerPathOverrideForTests(null);
        try
        {
            Assert.True(DevMode.DevLicenseBypassActive(new Settings { GoalsGuildDevMode = true }));
        }
        finally
        {
            DevMode.SetPackagedAppBinaryOverrideForTests(null);
        }
    }
}
