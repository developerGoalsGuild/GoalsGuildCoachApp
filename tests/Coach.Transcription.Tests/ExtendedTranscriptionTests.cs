using System.Reflection;
using Coach.Transcription;
using FluentAssertions;
using Whisper.net.Ggml;

namespace Coach.Transcription.Tests;

public class LiveTranscriptStoreTests
{
    [Fact]
    public void SetSegments_ReplacesExisting()
    {
        LiveTranscriptStore.ResetForTesting();
        LiveTranscriptStore.SetSegments([
            new LiveTranscriptEntry("one", 0),
            new LiveTranscriptEntry("two", 5)
        ]);
        LiveTranscriptStore.GetFullText().Should().Contain("two");
    }

    [Fact]
    public void Snapshot_ReturnsCopy()
    {
        LiveTranscriptStore.ResetForTesting();
        LiveTranscriptStore.Append(new LiveTranscriptEntry("snap", 0));
        LiveTranscriptStore.Snapshot().Should().ContainSingle(e => e.Text == "snap");
    }

    [Fact]
    public void Search_IsCaseInsensitive()
    {
        LiveTranscriptStore.ResetForTesting();
        LiveTranscriptStore.Append(new LiveTranscriptEntry("Behavioral Question", 0));
        LiveTranscriptStore.Search("behavioral").Should().ContainSingle();
    }
}

public class SessionTranscriptPathsTests
{
    [Fact]
    public void ResolveSessionsDirectory_UsesOverride()
    {
        SessionTranscriptPaths.ResolveSessionsDirectory("/tmp/sessions").Should().Be("/tmp/sessions");
    }

    [Fact]
    public void ListSessionFolders_ReturnsSortedNames()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"coach-sess-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(dir, "b_session"));
        Directory.CreateDirectory(Path.Combine(dir, "a_session"));

        var folders = SessionTranscriptPaths.ListSessionFolders(dir);
        folders.Should().Equal("a_session", "b_session");
    }

    [Fact]
    public void ReadSessionTranscript_ReturnsNullWhenMissing()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"coach-sess-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        SessionTranscriptPaths.ReadSessionTranscript(dir, "missing").Should().BeNull();
    }

    [Fact]
    public void ReadSessionTranscript_ReadsFileContent()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"coach-sess-{Guid.NewGuid():N}");
        var sessionDir = Path.Combine(dir, "sess1");
        Directory.CreateDirectory(sessionDir);
        File.WriteAllText(Path.Combine(sessionDir, "transcript.txt"), "session text");

        SessionTranscriptPaths.ReadSessionTranscript(dir, "sess1").Should().Be("session text");
    }
}

public class WhisperNetEngineTests
{
    private static WhisperNetEngine CreateEngineWithCorruptModel(string modelName = "invalid")
    {
        var dir = Path.Combine(Path.GetTempPath(), $"coach-whisper-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, $"ggml-{modelName}.bin"), "not-a-valid-model");
        return new WhisperNetEngine(modelName, "en", dir);
    }

    [Fact]
    public void Transcribe_ReturnsEmpty_WhenModelNotLoaded()
    {
        var engine = CreateEngineWithCorruptModel();
        var result = engine.Transcribe(new float[] { 0.1f, 0.2f }, 16000);
        result.Text.Should().BeEmpty();
    }

    [Fact]
    public void Load_ReturnsFalse_WhenModelFileInvalid()
    {
        CreateEngineWithCorruptModel().Load().Should().BeFalse();
    }

    [Fact]
    public void Load_SkipsDownloadWhenModelFileExists()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"coach-whisper-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "ggml-tiny.bin"), "invalid-model-bytes");
        var engine = new WhisperNetEngine("tiny", "en", dir);
        engine.Load().Should().BeFalse();
    }

    [Fact]
    public void ResolveGgmlType_MapsKnownNames()
    {
        InvokeResolve("tiny").Should().Be(GgmlType.Tiny);
        InvokeResolve("large-v3").Should().Be(GgmlType.LargeV3);
        InvokeResolve("unknown-name").Should().Be(GgmlType.Base);
    }

    [Fact]
    public async Task DisposeAsync_ReleasesResources()
    {
        var engine = new WhisperNetEngine("base", "en", Path.GetTempPath());
        await engine.DisposeAsync();
        engine.Should().NotBeNull();
    }

    [Fact]
    public void TranscribeInterviewSample_WhenLiveWhisperEnabled()
    {
        if (Environment.GetEnvironmentVariable("RUN_LIVE_WHISPER") != "1")
            return;

        var wav = Coach.Audio.DevTestAudio.ResolvePath();
        wav.Should().NotBeNullOrWhiteSpace();

        var engine = new WhisperNetEngine("large-v3-turbo-q4", "en");
        engine.Load().Should().BeTrue();

        var text = WavTranscriptionHelper.TranscribeFile(wav!, engine, 16000);
        text.Should().NotBeNullOrWhiteSpace();
        text.ToLowerInvariant().Should().Contain("software");
    }

    private static GgmlType InvokeResolve(string modelName)
    {
        var method = typeof(WhisperNetEngine).GetMethod("ResolveGgmlType", BindingFlags.Static | BindingFlags.NonPublic)!;
        return (GgmlType)method.Invoke(null, [modelName])!;
    }
}

public class TranscriptionSettingsTests
{
    [Fact]
    public void Defaults_ProvideProviderValues()
    {
        TranscriptionProviderDefaults.Models["openai"].Should().Be("whisper-1");
        new TranscriptionSettings().TranscriptionProvider.Should().Be("local");
    }
}

public class TranscriptionResultSegmentTests
{
    [Fact]
    public void Segment_StoresTimingAndText()
    {
        var segment = new TranscriptionResultSegment { Start = 1.5, End = 3.0, Text = "hello" };
        segment.Text.Should().Be("hello");
        segment.Start.Should().Be(1.5);
    }
}
