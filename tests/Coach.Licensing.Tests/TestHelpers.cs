using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Coach.Core.Config;
using Coach.Licensing;

namespace Coach.Licensing.Tests;

public sealed class MockHttpMessageHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

    public MockHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) =>
        _responder = responder;

    public List<HttpRequestMessage> Requests { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        Requests.Add(request);
        return Task.FromResult(_responder(request));
    }
}

internal static class TestJwt
{
    public static string Create(string promptKeyB64 = "", long? exp = null)
    {
        var payload = new Dictionary<string, object>();
        if (!string.IsNullOrEmpty(promptKeyB64))
        {
            payload["prompt_key"] = promptKeyB64;
        }

        if (exp.HasValue)
        {
            payload["exp"] = exp.Value;
        }

        var header = Base64Url(Encoding.UTF8.GetBytes("{\"alg\":\"none\"}"));
        var body = Base64Url(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload)));
        return $"{header}.{body}.sig";
    }

    private static string Base64Url(ReadOnlySpan<byte> data) =>
        Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

internal static class TempLicensePaths
{
    public static (string Dir, Settings Settings, LicenseStore Store, InMemorySecretStore Secrets) Create()
    {
        var dir = Path.Combine(Path.GetTempPath(), "coach-lic-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var settings = new Settings { DataDir = dir, LicenseCacheSecret = "test-secret" };
        var secrets = new InMemorySecretStore();
        var store = new LicenseStore(dir, secrets);
        return (dir, settings, store, secrets);
    }

    public static void Cleanup(string dir)
    {
        try
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
        catch
        {
            // Best effort cleanup.
        }
    }
}
