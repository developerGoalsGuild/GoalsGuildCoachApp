using Coach.Core.Config;
using Coach.Licensing;

namespace Coach.Licensing.Tests;

public class LicenseGuardTests
{
    [Fact]
    public void AssertLicensed_AllowsDevBypass()
    {
        LicenseGuard.SetDevBypassOverrideForTests(_ => true);
        try
        {
            LicenseGuard.AssertLicensed();
        }
        finally
        {
            LicenseGuard.SetDevBypassOverrideForTests(null);
        }
    }

    [Fact]
    public void AssertLicensed_ThrowsWhenRuntimeStateMissing()
    {
        LicenseGuard.ClearRuntimeLicenseState();
        LicenseGuard.SetDevBypassOverrideForTests(_ => false);
        try
        {
            var ex = Assert.Throws<InvalidOperationException>(() => LicenseGuard.AssertLicensed(new Settings()));
            Assert.Equal("License runtime state missing.", ex.Message);
        }
        finally
        {
            LicenseGuard.SetDevBypassOverrideForTests(null);
        }
    }

    [Fact]
    public void ValidateRuntimeState_SucceedsWithValidToken()
    {
        var (dir, _, store, _) = TempLicensePaths.Create();
        var token = TestJwt.Create(exp: DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds());
        LicenseGuard.SetRuntimeLicenseState(token, "bundle");

        try
        {
            LicenseGuard.ValidateRuntimeState(LicenseGuard.GetRuntimeLicenseState(), store);
        }
        finally
        {
            LicenseGuard.ClearRuntimeLicenseState();
            TempLicensePaths.Cleanup(dir);
        }
    }

    [Fact]
    public void ValidateRuntimeState_ThrowsOnAudioGateMismatch()
    {
        var token = TestJwt.Create(exp: DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds());
        LicenseGuard.SetRuntimeLicenseState(token, "bundle");
        LicenseGuard.SetAudioGateForTests("bad");
        var (dir, _, store, _) = TempLicensePaths.Create();

        try
        {
            var ex = Assert.Throws<InvalidOperationException>(() =>
                LicenseGuard.ValidateRuntimeState(LicenseGuard.GetRuntimeLicenseState(), store));
            Assert.Equal("License runtime guard mismatch.", ex.Message);
        }
        finally
        {
            LicenseGuard.ClearRuntimeLicenseState();
            TempLicensePaths.Cleanup(dir);
        }
    }

    [Fact]
    public void ValidateRuntimeState_ThrowsWhenJwtExpired()
    {
        var token = TestJwt.Create(exp: DateTimeOffset.UtcNow.AddHours(-1).ToUnixTimeSeconds());
        LicenseGuard.SetRuntimeLicenseState(token, "bundle");
        var (dir, _, store, _) = TempLicensePaths.Create();

        try
        {
            var ex = Assert.Throws<InvalidOperationException>(() =>
                LicenseGuard.ValidateRuntimeState(LicenseGuard.GetRuntimeLicenseState(), store));
            Assert.Equal("License token expired.", ex.Message);
        }
        finally
        {
            LicenseGuard.ClearRuntimeLicenseState();
            TempLicensePaths.Cleanup(dir);
        }
    }

    [Fact]
    public void ValidateRuntimeState_ThrowsWhenStoreExpiryPassed()
    {
        var (dir, _, store, _) = TempLicensePaths.Create();
        store.SetExpiresAt(DateTimeOffset.UtcNow.AddHours(-1).ToString("O"));
        var token = TestJwt.Create(exp: DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds());
        LicenseGuard.SetRuntimeLicenseState(token, "bundle");

        try
        {
            var ex = Assert.Throws<InvalidOperationException>(() =>
                LicenseGuard.ValidateRuntimeState(LicenseGuard.GetRuntimeLicenseState(), store));
            Assert.Equal("License expired.", ex.Message);
        }
        finally
        {
            LicenseGuard.ClearRuntimeLicenseState();
            TempLicensePaths.Cleanup(dir);
        }
    }

    [Fact]
    public void ValidateRuntimeState_ThrowsOnMalformedJwt()
    {
        var (dir, _, store, _) = TempLicensePaths.Create();
        var state = new Dictionary<string, string>
        {
            ["session_token"] = "not-a-jwt",
            ["audio_gate"] = "x",
        };

        try
        {
            Assert.Throws<InvalidOperationException>(() => LicenseGuard.ValidateRuntimeState(state, store));
        }
        finally
        {
            TempLicensePaths.Cleanup(dir);
        }
    }
}
