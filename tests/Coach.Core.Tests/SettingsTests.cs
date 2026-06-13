using Coach.Core.Config;
using Coach.Core.Utils;
using FluentAssertions;
using Microsoft.Extensions.Configuration;

namespace Coach.Core.Tests;

public class SettingsTests : IDisposable
{
    private readonly Dictionary<string, string?> _originalEnv = new();

    public SettingsTests()
    {
        SettingsProvider.ResetForTests();
    }

    public void Dispose()
    {
        foreach (var (key, value) in _originalEnv)
            Environment.SetEnvironmentVariable(key, value);
        SettingsProvider.ResetForTests();
    }

    private void SetEnv(string key, string? value)
    {
        if (!_originalEnv.ContainsKey(key))
            _originalEnv[key] = Environment.GetEnvironmentVariable(key);
        Environment.SetEnvironmentVariable(key, value);
    }

    [Fact]
    public void Load_AppliesDefaults()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        SetEnv("DATA_DIR", null);
        SetEnv("SESSIONS_DIR", null);
        SetEnv("LLM_PROVIDER", null);

        var settings = Settings.Load(repoRoot: temp);
        settings.LlmProvider.Should().Be("ollama");
        settings.UiLanguage.Should().Be("en");
        settings.EngagementWeeklyGoal.Should().Be(3);
        settings.LicenseApiUrl.Should().Be(AppConstants.ProductionLicenseValidateUrl);
    }

    [Fact]
    public void Normalize_UsesAppSupportDefaults()
    {
        var settings = new Settings { DataDir = "", SessionsDir = ".", DocsDir = "" };
        settings.Normalize();
        settings.DataDir.Should().EndWith("com.goalsguild");
        settings.SessionsDir.Should().EndWith("sessions");
    }

    [Fact]
    public void Load_ReadsEnvironmentOverrides()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        SetEnv("LLM_PROVIDER", "openai");
        SetEnv("UI_LANGUAGE", "pt");
        SetEnv("ENGAGEMENT_WEEKLY_GOAL", "5");
        SetEnv("DATA_DIR", temp);
        SetEnv("SESSIONS_DIR", null);
        SetEnv("KNOWLEDGE_BASE_DIR", null);

        var settings = Settings.Load(repoRoot: temp);
        settings.LlmProvider.Should().Be("openai");
        settings.UiLanguage.Should().Be("pt");
        settings.EngagementWeeklyGoal.Should().Be(5);
        settings.DataDir.Should().Be(temp);
    }

    [Theory]
    [InlineData("1", true)]
    [InlineData("true", true)]
    [InlineData("yes", true)]
    [InlineData("0", false)]
    [InlineData("false", false)]
    public void ParseBool_Works(string value, bool expected)
    {
        Settings.ParseBool(value).Should().Be(expected);
    }

    [Fact]
    public void Normalize_ClampsTranscriptionWindow()
    {
        var settings = new Settings
        {
            TranscriptionSegmentDuration = 0.5,
            TranscriptionOverlapDuration = 5
        };
        settings.Normalize();
        settings.TranscriptionSegmentDuration.Should().Be(1.0);
        settings.TranscriptionOverlapDuration.Should().BeLessOrEqualTo(settings.TranscriptionSegmentDuration - 0.1);
    }

    [Fact]
    public void Normalize_ResolvesBlankPaths()
    {
        var settings = new Settings
        {
            DataDir = "",
            SessionsDir = ".",
            DocsDir = ""
        };
        settings.Normalize();
        settings.DataDir.Should().Be(SettingsPaths.ComputeAppSupportDirectory());
        settings.SessionsDir.Should().EndWith("sessions");
    }

    [Fact]
    public void AppStoreEdition_ForcesContainerPaths()
    {
        var settings = new Settings
        {
            AppStoreEdition = true,
            DataDir = "/tmp/custom",
            DocsDir = "/tmp/docs"
        };
        settings.Normalize();
        settings.DataDir.Should().Be(SettingsPaths.ComputeAppSupportDirectory());
        settings.DocsDir.Should().EndWith("docs");
    }

    [Fact]
    public void EnsureDirs_CreatesDirectories()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        var settings = new Settings
        {
            DataDir = temp,
            SessionsDir = Path.Combine(temp, "sessions"),
            KnowledgeBaseDir = Path.Combine(temp, "kb"),
            ChromaDbDir = Path.Combine(temp, "chroma"),
            DocsDir = Path.Combine(temp, "docs")
        };

        settings.EnsureDirs();
        Directory.Exists(settings.SessionsDir).Should().BeTrue();
        Directory.Exists(settings.DocsDir).Should().BeTrue();
    }

    [Fact]
    public void WriteEnvFile_MergesAndBlanksSecrets()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        var envPath = Path.Combine(temp, ".env");
        File.WriteAllText(envPath, "LLM_PROVIDER=ollama\nOPENAI_API_KEY=secret\n");

        Settings.WriteEnvFile(new Dictionary<string, string>
        {
            ["LLM_PROVIDER"] = "openai",
            ["OPENAI_API_KEY"] = "new-secret",
            ["UI_LANGUAGE"] = "en"
        }, envPath);

        var text = File.ReadAllText(envPath);
        text.Should().Contain("LLM_PROVIDER=openai");
        text.Should().Contain("OPENAI_API_KEY=");
        text.Should().Contain("UI_LANGUAGE=en");
    }

    [Fact]
    public void GetSettings_ReturnsSingleton()
    {
        SettingsProvider.ResetForTests();
        var first = SettingsProvider.GetSettings();
        var second = SettingsProvider.GetSettings();
        ReferenceEquals(first, second).Should().BeTrue();
    }

    [Fact]
    public void RefreshRuntimeSettings_UpdatesInstance()
    {
        SettingsProvider.ResetForTests();
        SetEnv("LLM_PROVIDER", "anthropic");
        var settings = Settings.Load(repoRoot: TestEnvironment.CreateTempDirectory());
        settings.LlmProvider.Should().Be("anthropic");
    }

    [Fact]
    public void NotionEnabled_RequiresToken()
    {
        new Settings { NotionToken = "" }.NotionEnabled.Should().BeFalse();
        new Settings { NotionToken = "abc" }.NotionEnabled.Should().BeTrue();
    }
}
