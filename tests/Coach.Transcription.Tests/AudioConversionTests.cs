using Coach.Transcription;

namespace Coach.Transcription.Tests;

public class AudioConversionTests
{
    [Fact]
    public void FloatToWavBytes_produces_valid_header()
    {
        var audio = new float[] { 0f, 0.5f, -0.5f, 1f };
        var wav = AudioConversion.FloatToWavBytes(audio, 16000);
        Assert.True(wav.Length > 44);
        Assert.Equal('R', (char)wav[0]);
        Assert.Equal('I', (char)wav[1]);
        Assert.Equal('F', (char)wav[2]);
        Assert.Equal('F', (char)wav[3]);
    }

    [Fact]
    public void MockEngine_returns_configured_result()
    {
        var engine = new MockTranscriptionEngine(new TranscriptionResult
        {
            Text = "configured",
            Language = "pt"
        });

        engine.Load();
        var result = engine.Transcribe(new float[] { 0.1f, 0.2f }, 16000);

        Assert.Equal("configured", result.Text);
        Assert.Equal("pt", result.Language);
        Assert.Equal(1, engine.LoadCount);
        Assert.Equal(1, engine.TranscribeCount);
    }
}
