using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Coach.Core.Config;
using Coach.Licensing;

namespace Coach.Licensing.Tests;

public class LicenseServiceTests
{
    [Fact]
    public async Task ValidateWithKeyAsync_PersistsArtifactsAndRuntimeState()
    {
        var (dir, settings, store, secrets) = TempLicensePaths.Create();
        var token = TestJwt.Create(exp: DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds());
        var handler = new MockHttpMessageHandler(_ => JsonResponse(new
        {
            valid = true,
            session_token = token,
            prompt_bundle = "encrypted",
            cached_validation = "blob",
            license_type = "trial",
        }));
        var service = CreateService(settings, store, handler, new MachineIdProvider(() => "m", () => "m"));

        try
        {
            await service.ValidateWithKeyAsync("license-key");
            Assert.Equal("license-key", secrets.GetSecret("GOALSGUILD_LICENSE_KEY"));
            Assert.Equal(token, store.GetSessionToken());
            Assert.True(store.IsTrialUsed());
            Assert.Equal(token, LicenseGuard.GetRuntimeLicenseState()["session_token"]);
        }
        finally
        {
            LicenseGuard.ClearRuntimeLicenseState();
            TempLicensePaths.Cleanup(dir);
        }
    }

    [Fact]
    public async Task ActivateTrialWithTokenAsync_ThrowsWhenTrialAlreadyUsed()
    {
        var (dir, settings, store, _) = TempLicensePaths.Create();
        store.SetTrialUsed(true);
        var service = CreateService(settings, store, new MockHttpMessageHandler(_ => JsonResponse(new { ok = true })), new MachineIdProvider(() => "m", () => "m"));

        try
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.ActivateTrialWithTokenAsync("a@b.com", "token"));
        }
        finally
        {
            TempLicensePaths.Cleanup(dir);
        }
    }

    [Fact]
    public void UseCachedValidation_ReturnsFalseForDefaultSecretInProductionMode()
    {
        var (dir, settings, store, secrets) = TempLicensePaths.Create();
        settings = new Settings
        {
            DataDir = dir,
            LicenseCacheSecret = "dev-cache-secret",
            GoalsGuildDevMode = false,
        };
        store = new LicenseStore(dir, secrets);
        var machine = new MachineIdProvider(() => "m", () => "m");
        var payload = new Dictionary<string, object?>
        {
            ["license_key"] = "key",
            ["machine_id"] = machine.GetMachineId(),
            ["exp"] = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds(),
        };
        store.SaveValidationArtifacts("tok", "bundle", CacheValidation.SignCachePayload(payload, "dev-cache-secret"));
        var service = CreateService(settings, store, new MockHttpMessageHandler(_ => JsonResponse(new { ok = true })), machine);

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
    public void UseCachedValidation_SucceedsWithValidBlob()
    {
        var (dir, settings, store, secrets) = TempLicensePaths.Create();
        var machine = new MachineIdProvider(() => "m", () => "m");
        var payload = new Dictionary<string, object?>
        {
            ["license_key"] = "key",
            ["machine_id"] = machine.GetMachineId(),
            ["exp"] = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds(),
        };
        store.SaveValidationArtifacts("tok", "bundle", CacheValidation.SignCachePayload(payload, "test-secret"));
        var service = CreateService(settings, store, new MockHttpMessageHandler(_ => JsonResponse(new { ok = true })), machine);

        try
        {
            Assert.True(service.UseCachedValidation("key"));
            Assert.Equal("tok", LicenseGuard.GetRuntimeLicenseState()["session_token"]);
        }
        finally
        {
            LicenseGuard.ClearRuntimeLicenseState();
            TempLicensePaths.Cleanup(dir);
        }
    }

    [Fact]
    public async Task HeartbeatForeverAsync_ClearsStateWhenRevoked()
    {
        var (dir, settings, store, secrets) = TempLicensePaths.Create();
        var token = TestJwt.Create(exp: DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds());
        store.SaveValidationArtifacts(token, "bundle", "cache");
        LicenseGuard.SetRuntimeLicenseState(token, "bundle");
        settings = new Settings
        {
            DataDir = dir,
            LicenseHeartbeatIntervalSeconds = 30,
        };
        var handler = new MockHttpMessageHandler(_ => JsonResponse(new { ok = false, revoked = true }));
        var service = CreateService(settings, store, handler, new MachineIdProvider(() => "m", () => "m"));

        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        try
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.HeartbeatForeverAsync(cts.Token));
            Assert.Equal("", store.GetSessionToken());
            Assert.Empty(LicenseGuard.GetRuntimeLicenseState());
        }
        finally
        {
            LicenseGuard.ClearRuntimeLicenseState();
            TempLicensePaths.Cleanup(dir);
        }
    }

    private static LicenseService CreateService(
        Settings settings,
        LicenseStore store,
        MockHttpMessageHandler handler,
        IMachineIdProvider machineId)
    {
        var client = new LicenseApiClient(new HttpClient(handler), settings.LicenseApiUrl);
        return new LicenseService(settings, store, client, machineId);
    }

    private static HttpResponseMessage JsonResponse(object body) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"),
        };
}

public class PromptCryptoTests
{
    [Fact]
    public void ExtractPromptKeyFromJwt_ReturnsKeyBytes()
    {
        var key = RandomNumberGenerator.GetBytes(32);
        var jwt = TestJwt.Create(Convert.ToBase64String(key));
        var extracted = PromptCrypto.ExtractPromptKeyFromJwt(jwt);
        Assert.Equal(key, extracted);
    }

    [Fact]
    public void ExtractPromptKeyFromJwt_ThrowsForMalformedToken()
    {
        Assert.Throws<InvalidOperationException>(() => PromptCrypto.ExtractPromptKeyFromJwt("bad.token"));
    }

    [Fact]
    public void DecryptPromptBundle_RoundTripsAesGcmPayload()
    {
        var key = RandomNumberGenerator.GetBytes(32);
        var plaintext = Encoding.UTF8.GetBytes("{\"prompt\":\"hello\"}");
        var nonce = RandomNumberGenerator.GetBytes(12);
        var ciphertext = new byte[plaintext.Length];
        var tag = new byte[16];
        using (var aes = new AesGcm(key, 16))
        {
            aes.Encrypt(nonce, plaintext, ciphertext, tag);
        }

        var combined = new byte[ciphertext.Length + tag.Length];
        Buffer.BlockCopy(ciphertext, 0, combined, 0, ciphertext.Length);
        Buffer.BlockCopy(tag, 0, combined, ciphertext.Length, tag.Length);

        var bundle = JsonSerializer.Serialize(new
        {
            nonce = Convert.ToBase64String(nonce),
            ciphertext = Convert.ToBase64String(combined),
            aad = "",
        });

        var decrypted = PromptCrypto.DecryptPromptBundle(bundle, key);
        Assert.Equal("hello", decrypted["prompt"].GetString());
    }
}
