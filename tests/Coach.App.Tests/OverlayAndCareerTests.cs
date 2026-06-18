using Coach.App.I18n;
using Coach.App.Services;
using Coach.App.ViewModels;
using FluentAssertions;
using Xunit;

namespace Coach.App.Tests;

public class OverlaySuggestionParserTests
{
    [Fact]
    public void ParseBatch_BuildsStructuredCardsWithUrgency()
    {
        var payload = new Dictionary<string, object?>
        {
            ["suggestions"] = new List<object>
            {
                new Dictionary<string, object?>
                {
                    ["type"] = "question",
                    ["text"] = "Use STAR for this answer",
                    ["action"] = "Start with Situation",
                    ["urgency"] = "high"
                }
            }
        };

        var cards = OverlaySuggestionParser.ParseBatch(payload, "── 12:00:00 ──");
        cards.Should().HaveCount(1);
        cards[0].MainText.Should().Be("Use STAR for this answer");
        cards[0].ActionText.Should().Be("Start with Situation");
        cards[0].UrgencyColor.Should().Be("#f38ba8");
        cards[0].Icon.Should().Be("❓");
        cards[0].SeparatorLabel.Should().Be("── 12:00:00 ──");
    }

    [Fact]
    public void FormatForDashboard_IncludesActionWhenPresent()
    {
        var item = new OverlaySuggestionItem("💡", "Clarify scope", "Ask for examples", "#f9e2af");
        OverlaySuggestionParser.FormatForDashboard(item).Should().Contain("Ask for examples");
    }
}

public class OverlayViewModelTests
{
    [Fact]
    public void AddSuggestions_ShowsCardsAndHidesEmptyHint()
    {
        var vm = new OverlayViewModel();
        vm.AddSuggestions([new OverlaySuggestionItem("💬", "Tip", null, "#a6e3a1")]);
        vm.SuggestionCards.Should().HaveCount(1);
        vm.ShowEmptyHint.Should().BeFalse();
        vm.IsVisible.Should().BeTrue();
    }

    [Fact]
    public void Clear_RemovesCardsAndShowsEmptyHint()
    {
        var vm = new OverlayViewModel();
        vm.AddSuggestions([new OverlaySuggestionItem("💬", "Tip", null, "#a6e3a1")]);
        vm.Clear();
        vm.SuggestionCards.Should().BeEmpty();
        vm.ShowEmptyHint.Should().BeTrue();
    }

    [Fact]
    public void ToggleMinimize_UpdatesLabel()
    {
        Strings.SetLanguage("en");
        var vm = new OverlayViewModel();
        vm.RefreshStrings();
        vm.MinimizeLabel.Should().Be("▲");
        vm.ToggleMinimizeCommand.Execute(null);
        vm.IsMinimized.Should().BeTrue();
        vm.MinimizeLabel.Should().Be("▼");
    }
}

public class CareerViewModelTests
{
    [Fact]
    public void RunningAction_ShowsGeneratingOnActiveButtonOnly()
    {
        Strings.SetLanguage("en");
        var vm = new CareerViewModel();
        vm.RefreshStrings();
        vm.RunningAction = "cv";
        vm.IsRunning = true;

        vm.ReshapeButtonLabel.Should().Be(Strings.T("career_generating"));
        vm.CoverButtonLabel.Should().Be(vm.CoverLabel);
    }
}

public class HistoryViewModelTests
{
    [Fact]
    public void RefreshStrings_BuildsLocalizedFilterOptions()
    {
        Strings.SetLanguage("pt");
        var vm = new HistoryViewModel();
        vm.RefreshStrings();
        vm.FilterOptions.Should().NotBeEmpty();
        vm.FilterOptions[0].Label.Should().NotBe("all");
        Strings.SetLanguage("en");
    }
}
