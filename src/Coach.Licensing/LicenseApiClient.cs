using System.Net.Http.Json;
using System.Text.Json;

namespace Coach.Licensing;

public sealed class LicenseApiClient
{
    private readonly HttpClient _httpClient;
    private readonly string _baseUrl;
    private string _pinnedSha256 = "";
    private Func<bool>? _tlsPinCheck;

    public LicenseApiClient(HttpClient httpClient, string baseUrl)
    {
        _httpClient = httpClient;
        _baseUrl = baseUrl.TrimEnd('/');
    }

    public void SetPinnedCertSha256(string sha256Hex) =>
        _pinnedSha256 = (sha256Hex ?? "").Trim().ToLowerInvariant();

    internal void SetTlsPinCheckForTests(Func<bool>? check) => _tlsPinCheck = check;

    public async Task<Dictionary<string, JsonElement>> ValidateLicenseAsync(
        string licenseKey,
        string machineId,
        string appVersion,
        CancellationToken cancellationToken = default)
    {
        var payload = new
        {
            license_key = licenseKey,
            machine_id = machineId,
            app_version = appVersion,
        };

        return await PostAsync("validate", payload, cancellationToken, invalidKey: "valid", invalidValue: false);
    }

    public async Task<Dictionary<string, JsonElement>> ActivateTrialAsync(
        string email,
        string activationToken,
        string machineId,
        CancellationToken cancellationToken = default)
    {
        var payload = new
        {
            email,
            activation_token = activationToken,
            machine_id = machineId,
        };

        return await PostAsync("trials", payload, cancellationToken, invalidKey: "ok", invalidValue: false);
    }

    public async Task<Dictionary<string, JsonElement>> HeartbeatAsync(
        string sessionToken,
        CancellationToken cancellationToken = default)
    {
        var payload = new { session_token = sessionToken };
        return await PostAsync("heartbeat", payload, cancellationToken, invalidKey: "ok", invalidValue: false);
    }

    internal string BuildEndpoint(string path) => BuildEndpoint(_baseUrl, path);

    private static string BuildEndpoint(string baseUrl, string path)
    {
        var cleanPath = path.Trim('/');
        if (baseUrl.EndsWith("/validate", StringComparison.OrdinalIgnoreCase))
        {
            var root = baseUrl[..^"/validate".Length];
            return string.IsNullOrEmpty(cleanPath) ? root : $"{root}/{cleanPath}";
        }

        return string.IsNullOrEmpty(cleanPath) ? baseUrl : $"{baseUrl}/{cleanPath}";
    }

    private async Task<Dictionary<string, JsonElement>> PostAsync(
        string path,
        object body,
        CancellationToken cancellationToken,
        string invalidKey,
        bool invalidValue)
    {
        var url = BuildEndpoint(path);
        using var response = await _httpClient.PostAsJsonAsync(url, body, cancellationToken);
        Dictionary<string, JsonElement> payload;
        try
        {
            payload = await response.Content.ReadFromJsonAsync<Dictionary<string, JsonElement>>(cancellationToken: cancellationToken)
                      ?? new Dictionary<string, JsonElement>();
        }
        catch (JsonException)
        {
            payload = new Dictionary<string, JsonElement>();
        }

        if (!string.IsNullOrEmpty(_pinnedSha256) && _tlsPinCheck?.Invoke() == false)
        {
            return new Dictionary<string, JsonElement>
            {
                [invalidKey] = JsonSerializer.SerializeToElement(invalidValue),
                ["reason"] = JsonSerializer.SerializeToElement("tls_pin_mismatch"),
            };
        }

        if ((int)response.StatusCode >= 400)
        {
            var reason = GetReason(payload) ?? $"http_{(int)response.StatusCode}";
            return new Dictionary<string, JsonElement>
            {
                [invalidKey] = JsonSerializer.SerializeToElement(invalidValue),
                ["reason"] = JsonSerializer.SerializeToElement(reason),
            };
        }

        return payload;
    }

    private static string? GetReason(IReadOnlyDictionary<string, JsonElement> payload)
    {
        foreach (var key in new[] { "reason", "error", "message" })
        {
            if (payload.TryGetValue(key, out var value) && value.ValueKind == JsonValueKind.String)
            {
                return value.GetString();
            }
        }

        return null;
    }
}
