using Coach.Licensing;

namespace Coach.Licensing.Tests;

public class CacheValidationTests
{
    [Fact]
    public void SignAndVerify_RoundTripsPayload()
    {
        var payload = new Dictionary<string, object?>
        {
            ["license_key"] = "abc",
            ["machine_id"] = "machine-1",
            ["exp"] = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds(),
        };

        var blob = CacheValidation.SignCachePayload(payload, "secret");
        var verified = CacheValidation.VerifyCachePayload(blob, "secret");

        Assert.NotNull(verified);
        Assert.Equal("abc", verified!["license_key"]?.ToString());
        Assert.Equal("machine-1", verified["machine_id"]?.ToString());
    }

    [Fact]
    public void Verify_ReturnsNullForBadSignature()
    {
        var payload = new Dictionary<string, object?> { ["license_key"] = "abc" };
        var blob = CacheValidation.SignCachePayload(payload, "secret");

        Assert.Null(CacheValidation.VerifyCachePayload(blob, "wrong-secret"));
    }

    [Fact]
    public void Verify_ReturnsNullForExpiredPayload()
    {
        var payload = new Dictionary<string, object?>
        {
            ["license_key"] = "abc",
            ["exp"] = DateTimeOffset.UtcNow.AddHours(-1).ToUnixTimeSeconds(),
        };

        var blob = CacheValidation.SignCachePayload(payload, "secret");
        Assert.Null(CacheValidation.VerifyCachePayload(blob, "secret"));
    }

    [Fact]
    public void Verify_ReturnsNullForMalformedBlob()
    {
        Assert.Null(CacheValidation.VerifyCachePayload("not-json", "secret"));
        Assert.Null(CacheValidation.VerifyCachePayload("{}", "secret"));
    }
}
