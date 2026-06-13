using Coach.Core.Core;
using FluentAssertions;

namespace Coach.Core.Tests;

public class MeetingSessionTests
{
    [Fact]
    public void Start_CreatesOutputDirectory()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        var session = new MeetingSession();
        session.Start(CallSource.Teams, temp, "Senior Engineer Role");

        session.State.Should().Be(SessionState.Active);
        session.Source.Should().Be(CallSource.Teams);
        session.Title.Should().Be("Senior Engineer Role");
        session.OutputDir.Should().NotBeNullOrWhiteSpace();
        Directory.Exists(session.OutputDir).Should().BeTrue();
        Path.GetFileName(session.OutputDir).Should().Contain("teams_senior_engineer_role");
    }

    [Fact]
    public void Start_InvokesLicenseGuard()
    {
        var called = false;
        var guard = new TestLicenseGuard(() => called = true);
        var session = new MeetingSession();
        session.Start(CallSource.Manual, TestEnvironment.CreateTempDirectory(), "Test", guard);
        called.Should().BeTrue();
    }

    [Fact]
    public void End_SetsReviewState()
    {
        var session = new MeetingSession();
        session.Start(CallSource.Meet, TestEnvironment.CreateTempDirectory());
        session.End();

        session.State.Should().Be(SessionState.Review);
        session.EndedAt.Should().NotBeNull();
        session.DurationMinutes.Should().BeGreaterOrEqualTo(0);
    }

    [Fact]
    public void AddSegment_UpdatesLanguageAndTranscript()
    {
        var session = new MeetingSession();
        session.AddSegment(new TranscriptSegment
        {
            Text = "Hello",
            StartTs = 0,
            EndTs = 2,
            Speaker = "other",
            Language = "pt"
        });

        session.DetectedLanguage.Should().Be("pt");
        session.FullTranscript.Should().Contain("[Other] Hello");
    }

    [Fact]
    public void SwapSpeakers_InvertsLabels()
    {
        var session = new MeetingSession();
        session.AddSegment(new TranscriptSegment { Text = "A", StartTs = 0, EndTs = 1, Speaker = "me" });
        session.AddSegment(new TranscriptSegment { Text = "B", StartTs = 1, EndTs = 2, Speaker = "other" });
        session.SwapSpeakers();

        session.Segments[0].Speaker.Should().Be("other");
        session.Segments[1].Speaker.Should().Be("me");
    }

    [Fact]
    public void GetRecentText_ReturnsWindowedSegments()
    {
        var session = new MeetingSession();
        session.AddSegment(new TranscriptSegment { Text = "old", StartTs = 0, EndTs = 10, Speaker = "other" });
        session.AddSegment(new TranscriptSegment { Text = "new", StartTs = 70, EndTs = 75, Speaker = "me" });

        session.GetRecentText(60).Should().Contain("new");
        session.GetRecentText(60).Should().NotContain("old");
    }

    [Fact]
    public void GetRecentOtherTurns_MergesConsecutiveOtherSegments()
    {
        var session = new MeetingSession();
        session.AddSegment(new TranscriptSegment { Text = "Tell me", StartTs = 10, EndTs = 12, Speaker = "other" });
        session.AddSegment(new TranscriptSegment { Text = "about STAR", StartTs = 12, EndTs = 15, Speaker = "other" });
        session.AddSegment(new TranscriptSegment { Text = "Sure", StartTs = 16, EndTs = 18, Speaker = "me" });
        session.AddSegment(new TranscriptSegment { Text = "Next question?", StartTs = 20, EndTs = 22, Speaker = "other" });

        var turns = session.GetRecentOtherTurns(120);
        turns.Should().HaveCount(2);
        turns[0].Should().Be("Tell me about STAR");
        turns[1].Should().Be("Next question?");
    }

    [Fact]
    public void Metadata_ContainsExpectedFields()
    {
        var session = new MeetingSession();
        session.Start(CallSource.WhatsApp, TestEnvironment.CreateTempDirectory(), "Interview");
        session.AddSegment(new TranscriptSegment { Text = "Hi", StartTs = 0, EndTs = 1 });

        var meta = session.Metadata();
        meta["source"].Should().Be("whatsapp");
        meta["name"].Should().Be("Interview");
        meta["segment_count"].Should().Be(1);
    }

    [Theory]
    [InlineData("Hello World!", "hello_world")]
    [InlineData("", "")]
    [InlineData("A---B", "a_b")]
    public void SlugifyTitle_NormalizesInput(string title, string expected)
    {
        MeetingSession.SlugifyTitle(title).Should().Be(expected);
    }

    [Fact]
    public void TranscriptSegment_Formatted_IncludesTimestampAndSpeaker()
    {
        var segment = new TranscriptSegment
        {
            Text = "Answer",
            StartTs = 65,
            EndTs = 70,
            Speaker = "me"
        };
        segment.Formatted().Should().Be("[01:05] [Me] Answer");
    }

    private sealed class TestLicenseGuard : ILicenseGuard
    {
        private readonly Action _onAssert;

        public TestLicenseGuard(Action onAssert) => _onAssert = onAssert;

        public void AssertLicensed() => _onAssert();
    }
}
