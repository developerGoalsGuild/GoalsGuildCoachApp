using Coach.App.Services;
using Coach.App.I18n;
using Coach.Audio;
using FluentAssertions;
using Xunit;

namespace Coach.App.Tests;

public class HelpContentTests
{
    [Fact]
    public void GetSections_English_ReturnsMultipleTopics()
    {
        var sections = HelpContent.GetSections("en");
        Assert.NotEmpty(sections);
        Assert.Contains(sections, s => s.Key == "dashboard");
    }

    [Fact]
    public void GetSection_ReturnsDashboardWithRichBody()
    {
        Strings.SetLanguage("en");
        var section = HelpContent.GetSection("dashboard");
        section.Should().NotBeNull();
        section!.Body.Should().Contain("Export weekly digest");
    }

    [Fact]
    public void GetSection_ReturnsSettingsManualWithMlxNotes()
    {
        var section = HelpContent.GetSection("settings_manual");
        section.Should().NotBeNull();
        section!.Body.Should().Contain("MLX-LM");
    }

    [Theory]
    [InlineData("pt")]
    [InlineData("es")]
    [InlineData("fr")]
    public void GetSections_Localized_ReturnsTopics(string language)
    {
        var sections = HelpContent.GetSections(language);
        Assert.NotEmpty(sections);
    }
}

public class SckHelperLocatorTests
{
    [Fact]
    public void ResolveHelperPath_OnNonMac_ReturnsNull()
    {
        if (OperatingSystem.IsMacOS())
            return;

        Assert.Null(SckHelperLocator.ResolveHelperPath());
    }

    [Fact]
    public void IsSupported_OnNonMac_ReturnsFalse()
    {
        if (OperatingSystem.IsMacOS())
            return;

        Assert.False(SckHelperLocator.IsSupported());
    }
}
