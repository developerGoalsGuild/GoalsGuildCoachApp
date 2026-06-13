using Coach.Core.Config;
using Coach.Core.Utils;
using FluentAssertions;

namespace Coach.Core.Tests;

public class AppConstantsTests
{
    [Fact]
    public void ProductionUrls_AreFixed()
    {
        AppConstants.ProductionLicenseValidateUrl.Should().Be("https://www.goalsguild.com/api");
        AppConstants.ProductionLicenseUpgradeUrl.Should().Be("https://www.goalsguild.com/checkout");
        AppConstants.ProductionTrialUrl.Should().Be("https://www.goalsguild.com/trial");
    }
}

public class PlatformInfoTests
{
    [Fact]
    public void PlatformId_ReturnsKnownValue()
    {
        PlatformInfo.PlatformId.Should().BeOneOf(
            PlatformId.Windows,
            PlatformId.MacOS,
            PlatformId.Linux,
            PlatformId.Other);
    }

    [Fact]
    public void IsMethods_AreConsistent()
    {
        if (PlatformInfo.IsWindows())
            PlatformInfo.PlatformId.Should().Be(PlatformId.Windows);
        if (PlatformInfo.IsMacOS())
            PlatformInfo.PlatformId.Should().Be(PlatformId.MacOS);
        if (PlatformInfo.IsLinux())
            PlatformInfo.PlatformId.Should().Be(PlatformId.Linux);
    }
}

public class SettingsPathsTests
{
    [Fact]
    public void ComputeAppSupportDirectory_MatchesPlatform()
    {
        var path = SettingsPaths.ComputeAppSupportDirectory();
        path.Should().NotBeNullOrWhiteSpace();

        if (PlatformInfo.IsMacOS())
            path.Should().EndWith("com.goalsguild");
        else if (PlatformInfo.IsWindows())
            path.Should().EndWith("GoalsGuild Coach");
        else
            path.Should().Contain("wingman");
    }

    [Fact]
    public void DefaultSystemAudioDeviceName_MatchesPlatform()
    {
        var name = SettingsPaths.DefaultSystemAudioDeviceName();
        if (PlatformInfo.IsWindows())
            name.Should().Be("VoiceMeeter Output");
        else
            name.Should().Be("BlackHole 2ch");
    }

    [Fact]
    public void ResolveEnvFilePath_PrefersCwdThenRepoThenAppSupport()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        var appSupport = Path.Combine(temp, "support");
        Directory.CreateDirectory(appSupport);

        var cwdEnv = Path.Combine(Directory.GetCurrentDirectory(), ".env");
        var hadCwdEnv = File.Exists(cwdEnv);
        try
        {
            SettingsPaths.ResolveEnvFilePath(appSupport, repoRoot: Path.Combine(temp, "missing"))
                .Should().Be(Path.Combine(appSupport, ".env"));
        }
        finally
        {
            if (!hadCwdEnv && File.Exists(cwdEnv))
                File.Delete(cwdEnv);
        }
    }

    [Fact]
    public void LoadDotEnvIntoEnvironment_SetsVariables()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        var envFile = Path.Combine(temp, ".env");
        File.WriteAllText(envFile, "LLM_PROVIDER=openai\n# comment\nINVALID\nFOO=bar");

        var original = Environment.GetEnvironmentVariable("FOO");
        try
        {
            SettingsPaths.LoadDotEnvIntoEnvironment(envFile);
            Environment.GetEnvironmentVariable("FOO").Should().Be("bar");
        }
        finally
        {
            Environment.SetEnvironmentVariable("FOO", original);
        }
    }
}
