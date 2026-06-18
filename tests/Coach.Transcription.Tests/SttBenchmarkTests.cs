using Coach.Core.Config;
using Coach.Transcription;
using FluentAssertions;

namespace Coach.Transcription.Tests;

/// <summary>
/// Lightweight STT parity harness: verifies engine load + transcribe on synthetic audio.
/// Run with STT_BENCHMARK=1 to execute against the configured provider (may download models).
/// </summary>
public class SttBenchmarkTests
{
    [Fact]
    public void TranscribeSilence_DoesNotThrow_ForStubEngine()
    {
        var engine = new PassthroughBenchmarkEngine();
        engine.Load().Should().BeTrue();
        var audio = new float[16000];
        var result = engine.Transcribe(audio, 16000);
        result.ErrorCode.Should().BeNull();
    }

    [Fact]
    public async Task BenchmarkConfiguredEngine_WhenEnvSet()
    {
        if (!string.Equals(Environment.GetEnvironmentVariable("STT_BENCHMARK"), "1", StringComparison.Ordinal))
            return;

        var settings = new Settings
        {
            TranscriptionProvider = Environment.GetEnvironmentVariable("STT_BENCHMARK_PROVIDER") ?? "local",
            WhisperModel = Environment.GetEnvironmentVariable("STT_BENCHMARK_MODEL") ?? "tiny",
            LanguageHint = "en"
        };

        var engine = TranscriptionFactory.Create(new TranscriptionSettings
        {
            TranscriptionProvider = settings.TranscriptionProvider,
            WhisperModel = settings.WhisperModel,
            LanguageHint = settings.LanguageHint,
            OpenAiApiKey = settings.OpenAiApiKey,
            GroqApiKey = settings.GroqApiKey,
            DeepgramApiKey = settings.DeepgramApiKey
        });

        var loaded = await Task.Run(() => engine.Load());
        loaded.Should().BeTrue("STT engine should load for benchmark run");

        var sampleRate = 16000;
        var audio = GenerateTone(sampleRate, seconds: 1.0, frequencyHz: 440);
        var result = await Task.Run(() => engine.Transcribe(audio, sampleRate));
        result.ErrorCode.Should().BeNull();
    }

    private static float[] GenerateTone(int sampleRate, double seconds, double frequencyHz)
    {
        var count = (int)(sampleRate * seconds);
        var audio = new float[count];
        for (var i = 0; i < count; i++)
        {
            var t = i / (double)sampleRate;
            audio[i] = (float)(0.1 * Math.Sin(2 * Math.PI * frequencyHz * t));
        }

        return audio;
    }

    private sealed class PassthroughBenchmarkEngine : ITranscriptionEngine
    {
        public bool Load() => true;

        public TranscriptionResult Transcribe(ReadOnlySpan<float> audio, int sampleRate) =>
            new()
            {
                Text = "",
                Language = "en",
                Segments = []
            };
    }
}
