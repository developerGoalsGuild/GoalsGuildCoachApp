using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Coach.Licensing;

public static class PromptCrypto
{
    public static byte[] ExtractPromptKeyFromJwt(string jwtToken)
    {
        try
        {
            var parts = jwtToken.Split('.', 3);
            if (parts.Length != 3)
            {
                throw new InvalidOperationException("Invalid JWT prompt key payload");
            }

            var payloadJson = Encoding.UTF8.GetString(Base64UrlDecode(parts[1]));
            using var doc = JsonDocument.Parse(payloadJson);
            var keyB64 = doc.RootElement.GetProperty("prompt_key").GetString()
                         ?? throw new InvalidOperationException("Invalid JWT prompt key payload");
            return Convert.FromBase64String(keyB64);
        }
        catch (Exception ex) when (ex is not InvalidOperationException)
        {
            throw new InvalidOperationException("Invalid JWT prompt key payload", ex);
        }
    }

    public static Dictionary<string, JsonElement> DecryptPromptBundle(string promptBundle, byte[] promptKey)
    {
        try
        {
            using var doc = JsonDocument.Parse(promptBundle);
            var root = doc.RootElement;
            var nonce = Convert.FromBase64String(root.GetProperty("nonce").GetString()!);
            var combined = Convert.FromBase64String(root.GetProperty("ciphertext").GetString()!);
            ReadOnlySpan<byte> aad = root.TryGetProperty("aad", out var aadEl) && aadEl.ValueKind == JsonValueKind.String
                ? Convert.FromBase64String(aadEl.GetString()!)
                : ReadOnlySpan<byte>.Empty;

            if (combined.Length < 16)
            {
                throw new InvalidOperationException("Could not decrypt prompt bundle");
            }

            var ciphertextBody = combined[..^16];
            var tag = combined[^16..];
            var plaintext = new byte[ciphertextBody.Length];
            using var aes = new AesGcm(promptKey, tagSizeInBytes: 16);
            aes.Decrypt(nonce, ciphertextBody, tag, plaintext, aad);

            return JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(plaintext)
                   ?? throw new InvalidOperationException("Could not decrypt prompt bundle");
        }
        catch (Exception ex) when (ex is not InvalidOperationException)
        {
            throw new InvalidOperationException("Could not decrypt prompt bundle", ex);
        }
    }

    private static byte[] Base64UrlDecode(string data)
    {
        var padding = new string('=', (4 - data.Length % 4) % 4);
        var normalized = data.Replace('-', '+').Replace('_', '/') + padding;
        return Convert.FromBase64String(normalized);
    }
}
