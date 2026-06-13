using System.Net;
using Coach.Core.Config;
using Coach.Licensing;

namespace Coach.Licensing.Tests;

public class RemainingCoverageTests
{
    [Fact]
    public void UseCachedValidation_ReturnsFalseWhenSecretMissing()
    {
        var (dir, settings, store, _) = TempLicensePaths.Create();
        settings.LicenseCacheSecret = "";
        var service = new LicenseService(
            settings,
            store,
            new LicenseApiClient(new HttpClient(new MockHttpMessageHandler(_ => new HttpResponseMessage())), settings.LicenseApiUrl),
            new MachineIdProvider(() => "m", () => "m"));

        try
        {
            Assert.False(service.UseCachedValidation("key"));
        }
        finally
        {
            TempLicensePaths.Cleanup(dir);
        }
    }

    [Fact]
    public void UseCachedValidation_ReturnsFalseForMismatchedLicenseKey()
    {
        var (dir, settings, store, _) = TempLicensePaths.Create();
        var machine = new MachineIdProvider(() => "m", () => "m");
        var payload = new Dictionary<string, object?>
        {
            ["license_key"] = "other-key",
            ["machine_id"] = machine.GetMachineId(),
            ["exp"] = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds(),
        };
        store.SaveValidationArtifacts("tok", "bundle", CacheValidation.SignCachePayload(payload, "test-secret"));
        var service = new LicenseService(
            settings,
            store,
            new LicenseApiClient(new HttpClient(new MockHttpMessageHandler(_ => new HttpResponseMessage())), settings.LicenseApiUrl),
            machine);

        try
        {
            Assert.False(service.UseCachedValidation("key"));
        }
        finally
        {
            TempLicensePaths.Cleanup(dir);
        }
    }

    [Fact]
    public async Task ValidateOrRaiseAsync_ClearsStateWhenFallbackFails()
    {
        var (dir, settings, store, secrets) = TempLicensePaths.Create();
        secrets.SetSecret("GOALSGUILD_LICENSE_KEY", "key");
        var handler = new MockHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        var service = new LicenseService(
            settings,
            store,
            new LicenseApiClient(new HttpClient(handler), settings.LicenseApiUrl),
            new MachineIdProvider(() => "m", () => "m"));

        try
        {
            await service.ValidateOrRaiseAsync();
            Assert.Empty(LicenseGuard.GetRuntimeLicenseState());
        }
        finally
        {
            TempLicensePaths.Cleanup(dir);
        }
    }

    [Fact]
    public void DevMode_ReadsGoalsGuildDevModeFromEnvironment()
    {
        Environment.SetEnvironmentVariable("GOALSGUILD_DEV_MODE", "yes");
        DevMode.SetPackagedAppBinaryOverrideForTests(false);
        try
        {
            Assert.True(DevMode.IsDevMode(new Settings()));
        }
        finally
        {
            Environment.SetEnvironmentVariable("GOALSGUILD_DEV_MODE", null);
            DevMode.SetPackagedAppBinaryOverrideForTests(null);
        }
    }

    [Fact]
    public void FileSecretStore_GetSecretReturnsPersistedValue()
    {
        var dir = Path.Combine(Path.GetTempPath(), "coach-lic-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var store = new FileSecretStore(dir);
            store.SetSecret("GOALSGUILD_LICENSE_KEY", "value");
            Assert.Equal("value", store.GetSecret("GOALSGUILD_LICENSE_KEY"));
        }
        finally
        {
            TempLicensePaths.Cleanup(dir);
        }
    }
}
