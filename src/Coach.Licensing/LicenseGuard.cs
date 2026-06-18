using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Coach.Core.Config;

namespace Coach.Licensing;

public static class LicenseGuard
{
    private static readonly Dictionary<string, string> RuntimeState = new(StringComparer.Ordinal);
    private static Func<Settings, bool>? _devBypassOverride;

    internal static void SetDevBypassOverrideForTests(Func<Settings, bool>? bypass) =>
        _devBypassOverride = bypass;

    internal static void SetAudioGateForTests(string gate) => RuntimeState["audio_gate"] = gate;

    public static event Action? RuntimeStateChanged;

    public static void SetRuntimeLicenseState(string sessionToken, string promptBundle)
    {
        RuntimeState["session_token"] = sessionToken;
        RuntimeState["prompt_bundle"] = promptBundle;
        if (!string.IsNullOrEmpty(sessionToken))
        {
            RuntimeState["audio_gate"] = ComputeAudioGate(sessionToken);
        }
        RuntimeStateChanged?.Invoke();
    }

    public static void ClearRuntimeLicenseState()
    {
        RuntimeState.Clear();
        RuntimeStateChanged?.Invoke();
    }

    public static IReadOnlyDictionary<string, string> GetRuntimeLicenseState() =>
        new Dictionary<string, string>(RuntimeState);

    public static void AssertLicensed(Settings? settings = null, LicenseStore? store = null)
    {
        settings ??= new Settings();
        var appDir = string.IsNullOrWhiteSpace(settings.DataDir)
            ? SettingsProvider.AppSupportDir
            : settings.DataDir;

        if (_devBypassOverride?.Invoke(settings) == true || DevMode.DevLicenseBypassActive(settings))
        {
            return;
        }

        store ??= new LicenseStore(appDir, new FileSecretStore(appDir));
        ValidateRuntimeState(RuntimeState, store);
    }

    internal static void ValidateRuntimeState(IReadOnlyDictionary<string, string> state, LicenseStore store)
    {
        if (LicenseExpiry.IsExpiredAt(store.GetExpiresAt()))
        {
            throw new InvalidOperationException("License expired.");
        }

        if (!state.TryGetValue("session_token", out var token) || string.IsNullOrEmpty(token))
        {
            throw new InvalidOperationException("License runtime state missing.");
        }

        state.TryGetValue("audio_gate", out var gate);
        using var payload = DecodeJwtPayload(token);
        if (payload.RootElement.TryGetProperty("exp", out var expEl))
        {
            long exp = expEl.ValueKind switch
            {
                JsonValueKind.Number => expEl.GetInt64(),
                JsonValueKind.String when long.TryParse(expEl.GetString(), out var parsed) => parsed,
                _ => 0L,
            };

            if (exp > 0 && exp < DateTimeOffset.UtcNow.ToUnixTimeSeconds())
            {
                throw new InvalidOperationException("License token expired.");
            }
        }

        var expectedGate = ComputeAudioGate(token);
        if (string.IsNullOrEmpty(gate) ||
            !CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(gate),
                Encoding.UTF8.GetBytes(expectedGate)))
        {
            throw new InvalidOperationException("License runtime guard mismatch.");
        }
    }

    private static string ComputeAudioGate(string sessionToken)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(sessionToken));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes("audio_gate"))).ToLowerInvariant();
    }

    private static JsonDocument DecodeJwtPayload(string sessionToken)
    {
        var parts = sessionToken.Split('.', 3);
        if (parts.Length != 3)
        {
            throw new InvalidOperationException("License runtime state missing.");
        }

        var raw = Base64UrlDecode(parts[1]);
        return JsonDocument.Parse(raw);
    }

    private static byte[] Base64UrlDecode(string data)
    {
        var padding = new string('=', (4 - data.Length % 4) % 4);
        var normalized = data.Replace('-', '+').Replace('_', '/') + padding;
        return Convert.FromBase64String(normalized);
    }
}
