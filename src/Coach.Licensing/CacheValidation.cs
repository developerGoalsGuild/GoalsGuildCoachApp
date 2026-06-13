using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Coach.Licensing;

public static class CacheValidation
{
    public static string SignCachePayload(IReadOnlyDictionary<string, object?> payload, string secret)
    {
        var sorted = payload.OrderBy(kvp => kvp.Key, StringComparer.Ordinal)
            .ToDictionary(kvp => kvp.Key, kvp => kvp.Value);
        var json = JsonSerializer.Serialize(sorted, JsonOptions);
        var raw = Encoding.UTF8.GetBytes(json);
        var signature = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), raw);
        var envelope = new Dictionary<string, string>
        {
            ["payload"] = Base64UrlEncode(raw),
            ["sig"] = Base64UrlEncode(signature),
        };
        return JsonSerializer.Serialize(envelope);
    }

    public static Dictionary<string, object?>? VerifyCachePayload(string blob, string secret)
    {
        try
        {
            using var doc = JsonDocument.Parse(blob);
            var root = doc.RootElement;
            if (!root.TryGetProperty("payload", out var payloadEl) ||
                !root.TryGetProperty("sig", out var sigEl))
            {
                return null;
            }

            var payloadB64 = payloadEl.GetString();
            var sig = sigEl.GetString();
            if (string.IsNullOrEmpty(payloadB64) || string.IsNullOrEmpty(sig))
            {
                return null;
            }

            byte[] raw;
            try
            {
                raw = Base64UrlDecode(payloadB64);
            }
            catch (FormatException)
            {
                return null;
            }

            var expected = Base64UrlEncode(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), raw));
            if (!CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(expected),
                    Encoding.UTF8.GetBytes(sig)))
            {
                return null;
            }

            var payload = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(raw);
            if (payload is null)
            {
                return null;
            }

            if (payload.TryGetValue("exp", out var expEl))
            {
                var exp = expEl.ValueKind switch
                {
                    JsonValueKind.Number => expEl.GetInt64(),
                    JsonValueKind.String when long.TryParse(expEl.GetString(), out var parsed) => parsed,
                    _ => 0L,
                };

                if (exp > 0 && exp < DateTimeOffset.UtcNow.ToUnixTimeSeconds())
                {
                    return null;
                }
            }

            return payload.ToDictionary(
                kvp => kvp.Key,
                kvp => JsonElementToObject(kvp.Value));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
    };

    private static string Base64UrlEncode(ReadOnlySpan<byte> data) =>
        Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] Base64UrlDecode(string data)
    {
        var padding = new string('=', (4 - data.Length % 4) % 4);
        var normalized = data.Replace('-', '+').Replace('_', '/') + padding;
        return Convert.FromBase64String(normalized);
    }

    private static object? JsonElementToObject(JsonElement element) =>
        element.ValueKind switch
        {
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Number when element.TryGetInt64(out var l) => l,
            JsonValueKind.Number => element.GetDouble(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Null => null,
            _ => element.GetRawText(),
        };
}
