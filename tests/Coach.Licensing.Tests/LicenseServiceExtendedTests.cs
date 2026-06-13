using System.Net;
using System.Text;
using System.Text.Json;
using Coach.Core.Config;
using Coach.Licensing;

namespace Coach.Licensing.Tests;

public class LicenseServiceExtendedTests
{
    [Fact]
    public async Task ValidateOrRaiseAsync_ClearsStateInDevMode()
    {
        var (dir, settings, _, _) = TempLicensePaths.Create();
        settings.GoalsGuildDevMode = true;
        DevMode.SetPackagedAppBinaryOverrideForTests(false);
        var service = LicenseService.Create(settings);
        LicenseGuard.SetRuntimeLicenseState("tok", "bundle");

        try
        {
            await service.ValidateOrRaiseAsync();
            Assert.Empty(LicenseGuard.GetRuntimeLicenseState());
        }
        finally
        {
            DevMode.SetPackagedAppBinaryOverrideForTests(null);
            TempLicensePaths.Cleanup(dir);
        }
    }

    [Fact]
    public async Task ValidateOrRaiseAsync_ClearsStateWhenNoLicenseKey()
    {
        var (dir, settings, _, _) = TempLicensePaths.Create();
        var service = LicenseService.Create(settings);
        LicenseGuard.SetRuntimeLicenseState("tok", "bundle");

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
    public async Task ValidateOrRaiseAsync_FallsBackToCachedValidation()
    {
        var (dir, settings, store, secrets) = TempLicensePaths.Create();
        secrets.SetSecret("GOALSGUILD_LICENSE_KEY", "key");
        var machine = new MachineIdProvider(() => "m", () => "m");
        var payload = new Dictionary<string, object?>
        {
            ["license_key"] = "key",
            ["machine_id"] = machine.GetMachineId(),
            ["exp"] = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds(),
        };
        store.SaveValidationArtifacts("tok", "bundle", CacheValidation.SignCachePayload(payload, "test-secret"));

        var handler = new MockHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        var service = new LicenseService(settings, store, new LicenseApiClient(new HttpClient(handler), settings.LicenseApiUrl), machine);

        try
        {
            await service.ValidateOrRaiseAsync();
            Assert.Equal("tok", LicenseGuard.GetRuntimeLicenseState()["session_token"]);
        }
        finally
        {
            LicenseGuard.ClearRuntimeLicenseState();
            TempLicensePaths.Cleanup(dir);
        }
    }

    [Fact]
    public async Task ActivateTrialWithTokenAsync_ActivatesAndValidates()
    {
        var (dir, settings, store, _) = TempLicensePaths.Create();
        var token = TestJwt.Create(exp: DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds());
        var calls = 0;
        var handler = new MockHttpMessageHandler(_ =>
        {
            calls++;
            if (calls == 1)
            {
                return JsonResponse(new { ok = true, license_key = "new-key" });
            }

            return JsonResponse(new
            {
                valid = true,
                session_token = token,
                prompt_bundle = "bundle",
                cached_validation = "cache",
            });
        });
        var service = new LicenseService(
            settings,
            store,
            new LicenseApiClient(new HttpClient(handler), settings.LicenseApiUrl),
            new MachineIdProvider(() => "m", () => "m"));

        try
        {
            await service.ActivateTrialWithTokenAsync("user@example.com", "activation");
            Assert.Equal(2, calls);
            Assert.True(store.IsTrialUsed());
        }
        finally
        {
            LicenseGuard.ClearRuntimeLicenseState();
            TempLicensePaths.Cleanup(dir);
        }
    }

    [Fact]
    public void Create_BuildsServiceWithFileSecretStore()
    {
        var (dir, settings, _, _) = TempLicensePaths.Create();
        try
        {
            var service = LicenseService.Create(settings);
            Assert.NotNull(service);
        }
        finally
        {
            TempLicensePaths.Cleanup(dir);
        }
    }

    private static HttpResponseMessage JsonResponse(object body) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"),
        };
}

public class FileSecretStoreTests
{
    [Fact]
    public void PersistsAndReloadsSecrets()
    {
        var dir = Path.Combine(Path.GetTempPath(), "coach-lic-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var store = new FileSecretStore(dir);
            store.SetSecret("GOALSGUILD_LICENSE_KEY", "secret-value");
            var reloaded = new FileSecretStore(dir);
            Assert.Equal("secret-value", reloaded.GetSecret("GOALSGUILD_LICENSE_KEY"));

            store.SetSecret("GOALSGUILD_LICENSE_KEY", "");
            Assert.Equal("", store.GetSecret("GOALSGUILD_LICENSE_KEY"));
        }
        finally
        {
            TempLicensePaths.Cleanup(dir);
        }
    }
}

public class DevModeExtendedTests
{
    [Fact]
    public void IsDevMode_ReturnsTrueWhenSettingsFlagSet()
    {
        DevMode.SetPackagedAppBinaryOverrideForTests(false);
        try
        {
            Assert.True(DevMode.IsDevMode(new Settings { GoalsGuildDevMode = true }));
        }
        finally
        {
            DevMode.SetPackagedAppBinaryOverrideForTests(null);
        }
    }
}

public class MachineIdProviderDefaultTests
{
    [Fact]
    public void DefaultProvider_ReturnsSha256Hex()
    {
        var id = new MachineIdProvider().GetMachineId();
        Assert.Matches("^[0-9a-f]{64}$", id);
    }
}

public class LicenseStoreExtendedTests
{
    [Fact]
    public void ClearValidationArtifacts_RemovesPersistedData()
    {
        var (dir, _, store, secrets) = TempLicensePaths.Create();
        try
        {
            store.SaveValidationArtifacts("tok", "bundle", "cache", "2099-01-01T00:00:00Z");
            store.SetLastLicenseType("paid");
            store.ClearValidationArtifacts();
            Assert.Equal("", store.GetSessionToken());
            Assert.Equal("", store.GetPromptBundle());
            Assert.Equal("", store.GetExpiresAt());
            Assert.Equal("paid", store.GetLastLicenseType());
        }
        finally
        {
            TempLicensePaths.Cleanup(dir);
        }
    }

    [Fact]
    public void GetLicenseKey_UsesSettingsConstructor()
    {
        var (dir, settings, store, secrets) = TempLicensePaths.Create();
        store = new LicenseStore(settings, secrets);
        store.SetLicenseKey("abc");
        Assert.Equal("abc", store.GetLicenseKey());
        TempLicensePaths.Cleanup(dir);
    }
}

public class InMemorySecretStoreTests
{
    [Fact]
    public void SetSecret_EmptyValueRemovesKey()
    {
        var store = new InMemorySecretStore();
        store.SetSecret("k", "v");
        store.SetSecret("k", "");
        Assert.Equal("", store.GetSecret("k"));
    }
}

public class LicenseServiceFailureTests
{
    [Fact]
    public async Task ValidateWithKeyAsync_ThrowsWhenInvalid()
    {
        var (dir, settings, store, _) = TempLicensePaths.Create();
        var handler = new MockHttpMessageHandler(_ => JsonResponse(new { valid = false, reason = "revoked" }));
        var service = new LicenseService(
            settings,
            store,
            new LicenseApiClient(new HttpClient(handler), settings.LicenseApiUrl),
            new MachineIdProvider(() => "m", () => "m"));

        try
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.ValidateWithKeyAsync("bad-key"));
        }
        finally
        {
            TempLicensePaths.Cleanup(dir);
        }
    }

    [Fact]
    public async Task ValidateOrRaiseAsync_ClearsArtifactsOnTerminalFailure()
    {
        var (dir, settings, store, secrets) = TempLicensePaths.Create();
        secrets.SetSecret("GOALSGUILD_LICENSE_KEY", "key");
        store.SaveValidationArtifacts("tok", "bundle", "cache");
        var handler = new MockHttpMessageHandler(_ => JsonResponse(new { valid = false, reason = "license expired" }));
        var service = new LicenseService(
            settings,
            store,
            new LicenseApiClient(new HttpClient(handler), settings.LicenseApiUrl),
            new MachineIdProvider(() => "m", () => "m"));

        try
        {
            await service.ValidateOrRaiseAsync();
            Assert.Equal("", store.GetSessionToken());
            Assert.Empty(LicenseGuard.GetRuntimeLicenseState());
        }
        finally
        {
            TempLicensePaths.Cleanup(dir);
        }
    }

    [Fact]
    public void UseCachedValidation_RejectsMismatchedMachineId()
    {
        var (dir, settings, store, _) = TempLicensePaths.Create();
        var machine = new MachineIdProvider(() => "m", () => "m");
        var payload = new Dictionary<string, object?>
        {
            ["license_key"] = "key",
            ["machine_id"] = "other-machine",
            ["exp"] = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds(),
        };
        store.SaveValidationArtifacts("tok", "bundle", CacheValidation.SignCachePayload(payload, "test-secret"));
        var service = new LicenseService(
            settings,
            store,
            new LicenseApiClient(new HttpClient(new MockHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK))), settings.LicenseApiUrl),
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
    public async Task ActivateTrialWithTokenAsync_ThrowsWhenEmailNotVerified()
    {
        var (dir, settings, store, _) = TempLicensePaths.Create();
        var handler = new MockHttpMessageHandler(_ => JsonResponse(new { ok = false, reason = "Email not verified" }));
        var service = new LicenseService(
            settings,
            store,
            new LicenseApiClient(new HttpClient(handler), settings.LicenseApiUrl),
            new MachineIdProvider(() => "m", () => "m"));

        try
        {
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.ActivateTrialWithTokenAsync("user@example.com", "token"));
            Assert.Contains("email not verified", ex.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            TempLicensePaths.Cleanup(dir);
        }
    }

    [Fact]
    public void UseCachedValidation_ClearsArtifactsWhenExpired()
    {
        var (dir, settings, store, _) = TempLicensePaths.Create();
        store.SetExpiresAt(DateTimeOffset.UtcNow.AddHours(-1).ToString("O"));
        store.SaveValidationArtifacts("tok", "bundle", "cache");
        var service = new LicenseService(
            settings,
            store,
            new LicenseApiClient(new HttpClient(new MockHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK))), settings.LicenseApiUrl),
            new MachineIdProvider(() => "m", () => "m"));

        try
        {
            Assert.False(service.UseCachedValidation("key"));
            Assert.Equal("", store.GetSessionToken());
        }
        finally
        {
            TempLicensePaths.Cleanup(dir);
        }
    }

    [Fact]
    public void HasUsedTrial_ReflectsStoreState()
    {
        var (dir, settings, store, _) = TempLicensePaths.Create();
        var service = new LicenseService(
            settings,
            store,
            new LicenseApiClient(new HttpClient(new MockHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK))), settings.LicenseApiUrl),
            new MachineIdProvider(() => "m", () => "m"));

        try
        {
            Assert.False(service.HasUsedTrial());
            store.SetTrialUsed(true);
            Assert.True(service.HasUsedTrial());
        }
        finally
        {
            TempLicensePaths.Cleanup(dir);
        }
    }

    private static HttpResponseMessage JsonResponse(object body) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"),
        };
}

public class LicenseApiClientExtendedTests
{
    [Fact]
    public async Task ValidateLicenseAsync_HandlesNonJsonResponse()
    {
        var handler = new MockHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("not-json", Encoding.UTF8, "text/plain"),
        });
        var client = new LicenseApiClient(new HttpClient(handler), "https://example.com/api");
        var result = await client.ValidateLicenseAsync("key", "machine", "1.0.0");
        Assert.False(result.ContainsKey("valid"));
    }
}
