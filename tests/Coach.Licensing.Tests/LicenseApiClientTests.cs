using System.Net;
using System.Text;
using System.Text.Json;
using Coach.Licensing;

namespace Coach.Licensing.Tests;

public class LicenseApiClientTests
{
    [Fact]
    public void BuildEndpoint_FromValidateBase_RewritesSiblingPaths()
    {
        var client = new LicenseApiClient(new HttpClient(), "https://example.com/api/validate");
        Assert.Equal("https://example.com/api/heartbeat", client.BuildEndpoint("heartbeat"));
        Assert.Equal("https://example.com/api/trials", client.BuildEndpoint("trials"));
        Assert.Equal("https://example.com/api", client.BuildEndpoint(""));
    }

    [Fact]
    public async Task ValidateLicenseAsync_ParsesSuccessPayload()
    {
        var handler = new MockHttpMessageHandler(_ =>
            JsonResponse(HttpStatusCode.OK, new { valid = true, session_token = "tok" }));
        var client = new LicenseApiClient(new HttpClient(handler), "https://example.com/api");

        var result = await client.ValidateLicenseAsync("key", "machine", "1.0.0");

        Assert.True(result["valid"].GetBoolean());
        Assert.Equal("tok", result["session_token"].GetString());
        Assert.Equal("https://example.com/api/validate", handler.Requests[0].RequestUri!.ToString());
    }

    [Fact]
    public async Task ValidateLicenseAsync_ReturnsReasonOnHttpError()
    {
        var handler = new MockHttpMessageHandler(_ =>
            JsonResponse(HttpStatusCode.BadRequest, new { reason = "invalid_license" }));
        var client = new LicenseApiClient(new HttpClient(handler), "https://example.com/api");

        var result = await client.ValidateLicenseAsync("key", "machine", "1.0.0");

        Assert.False(result["valid"].GetBoolean());
        Assert.Equal("invalid_license", result["reason"].GetString());
    }

    [Fact]
    public async Task ActivateTrialAsync_ReturnsReasonWhenOkFalse()
    {
        var handler = new MockHttpMessageHandler(_ =>
            JsonResponse(HttpStatusCode.OK, new { ok = false, message = "email not verified" }));
        var client = new LicenseApiClient(new HttpClient(handler), "https://example.com/api");

        var result = await client.ActivateTrialAsync("a@b.com", "token", "machine");

        Assert.False(result["ok"].GetBoolean());
        Assert.Equal("email not verified", result["message"].GetString());
    }

    [Fact]
    public async Task HeartbeatAsync_ReturnsReasonOnHttpError()
    {
        var handler = new MockHttpMessageHandler(_ =>
            JsonResponse(HttpStatusCode.Unauthorized, new { reason = "expired" }));
        var client = new LicenseApiClient(new HttpClient(handler), "https://example.com/api");

        var result = await client.HeartbeatAsync("session");

        Assert.False(result["ok"].GetBoolean());
        Assert.Equal("expired", result["reason"].GetString());
    }

    [Fact]
    public async Task PostAsync_ReturnsTlsPinMismatchWhenCheckFails()
    {
        var handler = new MockHttpMessageHandler(_ =>
            JsonResponse(HttpStatusCode.OK, new { valid = true }));
        var client = new LicenseApiClient(new HttpClient(handler), "https://example.com/api");
        client.SetPinnedCertSha256("abc123");
        client.SetTlsPinCheckForTests(() => false);

        var result = await client.ValidateLicenseAsync("key", "machine", "1.0.0");

        Assert.False(result["valid"].GetBoolean());
        Assert.Equal("tls_pin_mismatch", result["reason"].GetString());
    }

    private static HttpResponseMessage JsonResponse(HttpStatusCode status, object body)
    {
        return new HttpResponseMessage(status)
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"),
        };
    }
}
