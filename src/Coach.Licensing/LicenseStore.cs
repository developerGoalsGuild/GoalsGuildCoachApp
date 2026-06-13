using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Coach.Core.Config;

namespace Coach.Licensing;

public sealed class LicenseStore
{
    private const string LicenseKeyName = "GOALSGUILD_LICENSE_KEY";
    private const string SessionTokenName = "GOALSGUILD_LICENSE_SESSION_TOKEN";
    private const string CacheBlobName = "GOALSGUILD_LICENSE_CACHE_BLOB";

    private readonly ISecretStore _secrets;
    private readonly string _bundlePath;
    private readonly string _statePath;

    public LicenseStore(Settings settings, ISecretStore secrets)
        : this(settings.DataDir, secrets)
    {
    }

    public LicenseStore(string appSupportDir, ISecretStore secrets)
    {
        _secrets = secrets;
        _bundlePath = Path.Combine(appSupportDir, "license_prompt_bundle.json");
        _statePath = Path.Combine(appSupportDir, "license_state.json");
    }

    public string GetLicenseKey() => _secrets.GetSecret(LicenseKeyName);

    public void SetLicenseKey(string key) => _secrets.SetSecret(LicenseKeyName, key.Trim());

    public void SaveValidationArtifacts(
        string sessionToken,
        string promptBundle,
        string cachedValidation,
        string expiresAt = "")
    {
        if (!string.IsNullOrEmpty(sessionToken))
        {
            _secrets.SetSecret(SessionTokenName, sessionToken);
        }

        if (!string.IsNullOrEmpty(cachedValidation))
        {
            _secrets.SetSecret(CacheBlobName, cachedValidation);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(_bundlePath)!);
        File.WriteAllText(
            _bundlePath,
            JsonSerializer.Serialize(new { prompt_bundle = promptBundle }),
            Encoding.UTF8);

        if (!string.IsNullOrWhiteSpace(expiresAt))
        {
            SetExpiresAt(expiresAt);
        }
    }

    public void ClearValidationArtifacts()
    {
        _secrets.SetSecret(SessionTokenName, "");
        _secrets.SetSecret(CacheBlobName, "");

        var state = ReadState();
        state.Remove("expires_at");
        WriteState(state);

        try
        {
            if (File.Exists(_bundlePath))
            {
                File.Delete(_bundlePath);
            }
        }
        catch
        {
            // Best effort cleanup.
        }
    }

    public void SetExpiresAt(string expiresAt)
    {
        var state = ReadState();
        state["expires_at"] = JsonSerializer.SerializeToElement((expiresAt ?? "").Trim());
        WriteState(state);
    }

    public string GetExpiresAt()
    {
        var state = ReadState();
        if (!state.TryGetValue("expires_at", out var value))
        {
            return "";
        }

        return value.ValueKind == JsonValueKind.String ? value.GetString()?.Trim() ?? "" : value.ToString();
    }

    public string GetSessionToken() => _secrets.GetSecret(SessionTokenName);

    public string GetCachedValidation() => _secrets.GetSecret(CacheBlobName);

    public string GetPromptBundle()
    {
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(_bundlePath, Encoding.UTF8));
            if (doc.RootElement.TryGetProperty("prompt_bundle", out var bundle))
            {
                return bundle.GetString() ?? "";
            }
        }
        catch
        {
            // Missing or invalid bundle file.
        }

        return "";
    }

    public void SetTrialUsed(bool used = true)
    {
        var state = ReadState();
        state["trial_used"] = JsonSerializer.SerializeToElement(used);
        WriteState(state);
    }

    public bool IsTrialUsed()
    {
        var state = ReadState();
        return state.TryGetValue("trial_used", out var value) && ParseStateBool(value);
    }

    public void SetLastLicenseType(string licenseType)
    {
        var state = ReadState();
        state["last_license_type"] = JsonSerializer.SerializeToElement((licenseType ?? "").Trim().ToLowerInvariant());
        WriteState(state);
    }

    public string GetLastLicenseType()
    {
        var state = ReadState();
        if (!state.TryGetValue("last_license_type", out var value))
        {
            return "";
        }

        return value.ValueKind == JsonValueKind.String
            ? value.GetString()?.Trim().ToLowerInvariant() ?? ""
            : value.ToString().Trim().ToLowerInvariant();
    }

    private Dictionary<string, JsonElement> ReadState()
    {
        try
        {
            var json = File.ReadAllText(_statePath, Encoding.UTF8);
            if (json.Length > 0 && json[0] == '\uFEFF')
            {
                json = json[1..];
            }

            return JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json)
                   ?? new Dictionary<string, JsonElement>();
        }
        catch
        {
            return new Dictionary<string, JsonElement>();
        }
    }

    private void WriteState(Dictionary<string, JsonElement> state)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_statePath)!);
        File.WriteAllText(_statePath, JsonSerializer.Serialize(state), Encoding.UTF8);
    }

    private static bool ParseStateBool(JsonElement value, bool defaultValue = false) =>
        value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.String => ParseStateBoolString(value.GetString(), defaultValue),
            JsonValueKind.Number => value.TryGetDouble(out var n) && n != 0,
            _ => defaultValue,
        };

    private static bool ParseStateBoolString(string? value, bool defaultValue = false)
    {
        if (value is null)
        {
            return defaultValue;
        }

        return value.Trim().ToLowerInvariant() switch
        {
            "1" or "true" or "yes" or "on" => true,
            "0" or "false" or "no" or "off" or "" => false,
            _ => false,
        };
    }
}
