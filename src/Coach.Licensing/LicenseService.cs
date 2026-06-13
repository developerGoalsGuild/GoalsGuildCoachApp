using System.Text.Json;
using Coach.Core.Config;

namespace Coach.Licensing;

public sealed class LicenseService
{
    private readonly Settings _settings;
    private readonly LicenseStore _store;
    private readonly LicenseApiClient _client;
    private readonly IMachineIdProvider _machineId;

    public LicenseService(
        Settings settings,
        LicenseStore store,
        LicenseApiClient client,
        IMachineIdProvider machineId)
    {
        _settings = settings;
        _store = store;
        _client = client;
        _machineId = machineId;
    }

    public static LicenseService Create(Settings settings, HttpClient? httpClient = null)
    {
        var secrets = new FileSecretStore(settings.DataDir);
        var store = new LicenseStore(settings, secrets);
        httpClient ??= new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        var client = new LicenseApiClient(httpClient, settings.LicenseApiUrl);
        client.SetPinnedCertSha256(settings.LicenseApiCertSha256);
        return new LicenseService(settings, store, client, new MachineIdProvider());
    }

    public async Task ValidateOrRaiseAsync(CancellationToken cancellationToken = default)
    {
        if (DevMode.IsDevMode(_settings) || BuildFlavor.IsNoLicenseBuild())
        {
            LicenseGuard.ClearRuntimeLicenseState();
            return;
        }

        var key = _store.GetLicenseKey();
        if (string.IsNullOrEmpty(key))
        {
            LicenseGuard.ClearRuntimeLicenseState();
            return;
        }

        try
        {
            await ValidateWithKeyAsync(key, persistKey: false, cancellationToken);
        }
        catch (Exception ex) when (ValidationFailureIsTerminal(ex))
        {
            _store.ClearValidationArtifacts();
            LicenseGuard.ClearRuntimeLicenseState();
        }
        catch
        {
            if (!UseCachedValidation(key))
            {
                LicenseGuard.ClearRuntimeLicenseState();
            }
        }
    }

    public async Task<IReadOnlyDictionary<string, JsonElement>> ValidateWithKeyAsync(
        string licenseKey,
        bool persistKey = true,
        CancellationToken cancellationToken = default)
    {
        var machineId = _machineId.GetMachineId();
        _client.SetPinnedCertSha256(_settings.LicenseApiCertSha256);
        var payload = await _client.ValidateLicenseAsync(
            licenseKey,
            machineId,
            GetAppVersion(),
            cancellationToken);

        if (!payload.TryGetValue("valid", out var validEl) ||
            validEl.ValueKind is not JsonValueKind.True)
        {
            var reason = payload.TryGetValue("reason", out var reasonEl) && reasonEl.ValueKind == JsonValueKind.String
                ? reasonEl.GetString()
                : "invalid_license";
            throw new InvalidOperationException($"License validation failed: {reason}");
        }

        if (persistKey)
        {
            _store.SetLicenseKey(licenseKey);
        }

        var licenseType = payload.TryGetValue("license_type", out var typeEl) && typeEl.ValueKind == JsonValueKind.String
            ? typeEl.GetString() ?? ""
            : "";
        if (!string.IsNullOrWhiteSpace(licenseType))
        {
            _store.SetLastLicenseType(licenseType);
            if (licenseType.Equals("trial", StringComparison.OrdinalIgnoreCase))
            {
                _store.SetTrialUsed(true);
            }
        }

        var token = GetString(payload, "session_token");
        var promptBundle = GetString(payload, "prompt_bundle");
        var cachedValidation = GetString(payload, "cached_validation");
        var expiresAt = GetString(payload, "expires_at");

        _store.SaveValidationArtifacts(token, promptBundle, cachedValidation, expiresAt);
        LicenseGuard.SetRuntimeLicenseState(token, promptBundle);
        return payload;
    }

    public async Task<IReadOnlyDictionary<string, JsonElement>> ActivateTrialWithTokenAsync(
        string email,
        string activationToken,
        CancellationToken cancellationToken = default)
    {
        if (_store.IsTrialUsed())
        {
            throw new InvalidOperationException(
                "Trial already used on this device/account. Please activate a paid license.");
        }

        _client.SetPinnedCertSha256(_settings.LicenseApiCertSha256);
        var payload = await _client.ActivateTrialAsync(
            email.Trim().ToLowerInvariant(),
            activationToken.Trim(),
            _machineId.GetMachineId(),
            cancellationToken);

        if (!payload.TryGetValue("ok", out var okEl) || okEl.ValueKind is not JsonValueKind.True)
        {
            var reason = payload.TryGetValue("reason", out var reasonEl) && reasonEl.ValueKind == JsonValueKind.String
                ? reasonEl.GetString() ?? "trial_activation_failed"
                : "trial_activation_failed";

            if (reason.Contains("not verified", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "Trial activation failed: email not verified yet. " +
                    "Open the verification link from your trial email, then activate here with the same address.");
            }

            throw new InvalidOperationException($"Trial activation failed: {reason}");
        }

        var licenseKey = GetString(payload, "license_key");
        if (string.IsNullOrEmpty(licenseKey))
        {
            throw new InvalidOperationException("Trial activated but no license key was returned.");
        }

        await ValidateWithKeyAsync(licenseKey, persistKey: true, cancellationToken);
        _store.SetTrialUsed(true);
        return payload;
    }

    public bool HasUsedTrial() => _store.IsTrialUsed();

    public bool UseCachedValidation(string licenseKey)
    {
        if (LicenseExpiry.IsExpiredAt(_store.GetExpiresAt()))
        {
            _store.ClearValidationArtifacts();
            return false;
        }

        var secret = _settings.LicenseCacheSecret.Trim();
        if (string.IsNullOrEmpty(secret))
        {
            return false;
        }

        if (secret is "dev-cache-secret" or "changeme" or "default" &&
            !DevMode.IsDevMode(_settings) &&
            !BuildFlavor.IsNoLicenseBuild())
        {
            return false;
        }

        var blob = _store.GetCachedValidation();
        var token = _store.GetSessionToken();
        var bundle = _store.GetPromptBundle();
        if (string.IsNullOrEmpty(blob) || string.IsNullOrEmpty(token))
        {
            return false;
        }

        var payload = CacheValidation.VerifyCachePayload(blob, secret);
        if (payload is null)
        {
            return false;
        }

        if (!payload.TryGetValue("license_key", out var keyObj) ||
            keyObj?.ToString() != licenseKey)
        {
            return false;
        }

        if (!payload.TryGetValue("machine_id", out var machineObj) ||
            machineObj?.ToString() != _machineId.GetMachineId())
        {
            return false;
        }

        LicenseGuard.SetRuntimeLicenseState(token, bundle);
        return true;
    }

    public async Task HeartbeatForeverAsync(CancellationToken cancellationToken = default)
    {
        if (DevMode.IsDevMode(_settings) || BuildFlavor.IsNoLicenseBuild())
        {
            return;
        }

        var interval = Math.Max(30, _settings.LicenseHeartbeatIntervalSeconds);
        while (!cancellationToken.IsCancellationRequested)
        {
            var state = LicenseGuard.GetRuntimeLicenseState();
            if (state.TryGetValue("session_token", out var token) && !string.IsNullOrEmpty(token))
            {
                try
                {
                    _client.SetPinnedCertSha256(_settings.LicenseApiCertSha256);
                    var res = await _client.HeartbeatAsync(token, cancellationToken);
                    if ((res.TryGetValue("revoked", out var revoked) && revoked.ValueKind == JsonValueKind.True) ||
                        (res.TryGetValue("reason", out var reasonEl) &&
                         reasonEl.ValueKind == JsonValueKind.String &&
                         reasonEl.GetString()?.Equals("expired", StringComparison.OrdinalIgnoreCase) == true))
                    {
                        _store.ClearValidationArtifacts();
                        LicenseGuard.ClearRuntimeLicenseState();
                        throw new InvalidOperationException("license_revoked");
                    }

                    var refreshed = GetString(res, "refreshed_token");
                    if (!string.IsNullOrEmpty(refreshed))
                    {
                        _store.SaveValidationArtifacts(
                            refreshed,
                            state.TryGetValue("prompt_bundle", out var bundle) ? bundle : "",
                            _store.GetCachedValidation(),
                            _store.GetExpiresAt());
                        LicenseGuard.SetRuntimeLicenseState(
                            refreshed,
                            state.TryGetValue("prompt_bundle", out bundle) ? bundle : "");
                    }

                    if (res.TryGetValue("ok", out var okEl) && okEl.ValueKind is JsonValueKind.False)
                    {
                        var reason = res.TryGetValue("reason", out var r) && r.ValueKind == JsonValueKind.String
                            ? r.GetString()
                            : "heartbeat_failed";
                        throw new InvalidOperationException(reason);
                    }
                }
                catch (InvalidOperationException ex) when (ex.Message == "license_revoked")
                {
                    throw;
                }
                catch
                {
                    // Keep app responsive; licensing re-check happens next startup.
                }
            }

            await Task.Delay(TimeSpan.FromSeconds(interval), cancellationToken);
        }
    }

    private static bool ValidationFailureIsTerminal(Exception exc)
    {
        var msg = exc.Message.ToLowerInvariant();
        return msg.Contains("expired") || msg.Contains("revoked") || msg.Contains("machine_mismatch");
    }

    private static string GetAppVersion()
    {
        var assembly = typeof(LicenseService).Assembly.GetName().Version;
        return assembly?.ToString(3) ?? "1.1.1";
    }

    private static string GetString(IReadOnlyDictionary<string, JsonElement> payload, string key) =>
        payload.TryGetValue(key, out var el) && el.ValueKind == JsonValueKind.String
            ? el.GetString() ?? ""
            : "";
}
