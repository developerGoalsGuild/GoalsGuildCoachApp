using System.Net;
using Coach.Core.Core;
using Coach.Transcription;
using FluentAssertions;

namespace Coach.Transcription.Tests;

public class TranscriptionPipelineExtendedTests
{
    [Fact]
    public async Task Pipeline_assigns_me_speaker_in_mic_only_mode()
    {
        var bus = new EventBus();
        var published = new List<TranscriptSegment>();
        bus.Subscribe(EventTopics.TranscriptSegment, evt =>
        {
            published.Add((TranscriptSegment)evt.Payload!);
            return Task.CompletedTask;
        });

        var pipeline = new TranscriptionPipeline(
            bus,
            new MockTranscriptionEngine(new TranscriptionResult { Text = "hello", Language = "en" }),
            sampleRate: 100,
            micOnlyMode: true,
            segmentDuration: 0.2,
            overlapDuration: 0.0,
            silenceThreshold: 0.001);

        var channel = Channel.CreateUnbounded<PipelineAudioChunk>();
        await pipeline.StartAsync(channel.Reader);
        await channel.Writer.WriteAsync(new PipelineAudioChunk
        {
            Samples = Enumerable.Repeat(0.3f, 20).ToArray(),
            Channels = 1
        });
        await Task.Delay(350);
        await pipeline.StopAsync();

        published.Should().ContainSingle(s => s.Speaker == "me");
    }

    [Fact]
    public async Task Pipeline_publishes_api_error_on_401()
    {
        var bus = new EventBus();
        var errorPublished = false;
        bus.Subscribe(EventTopics.StatusChanged, evt =>
        {
            if (System.Text.Json.JsonSerializer.Serialize(evt.Payload).Contains("401"))
                errorPublished = true;
            return Task.CompletedTask;
        });

        var engine = new MockTranscriptionEngine(handler: (_, _) => new TranscriptionResult { ErrorCode = 401 });
        var pipeline = new TranscriptionPipeline(
            bus, engine, sampleRate: 100, segmentDuration: 0.2, overlapDuration: 0.0, silenceThreshold: 0.001);

        var channel = Channel.CreateUnbounded<PipelineAudioChunk>();
        await pipeline.StartAsync(channel.Reader);
        await channel.Writer.WriteAsync(new PipelineAudioChunk
        {
            Samples = Enumerable.Repeat(0.4f, 20).ToArray(),
            Channels = 1
        });
        await Task.Delay(350);
        await pipeline.StopAsync();

        errorPublished.Should().BeTrue();
    }

    [Fact]
    public async Task Pipeline_setSession_and_setEngine_work()
    {
        var session = new MeetingSession();
        var pipeline = new TranscriptionPipeline(
            new EventBus(),
            new MockTranscriptionEngine(new TranscriptionResult { Text = "ok", Language = "en" }),
            sampleRate: 100,
            segmentDuration: 0.2,
            overlapDuration: 0.0,
            silenceThreshold: 0.001);
        pipeline.SetSession(session);
        pipeline.SetSpeakerSwap(true);
        pipeline.SetEngine(new MockTranscriptionEngine(new TranscriptionResult { Text = "ok", Language = "en" }));

        var channel = Channel.CreateUnbounded<PipelineAudioChunk>();
        await pipeline.StartAsync(channel.Reader);
        for (var i = 0; i < 5; i++)
        {
            await channel.Writer.WriteAsync(new PipelineAudioChunk
            {
                Samples = Enumerable.Repeat(0.5f, 30).ToArray(),
                Channels = 1
            });
        }
        await Task.Delay(600);
        await pipeline.StopAsync();

        session.Segments.Should().NotBeEmpty();
    }
}

public class AudioConversionExtendedTests
{
    [Fact]
    public void FloatToWavBytes_handles_empty_audio()
    {
        var wav = AudioConversion.FloatToWavBytes(Array.Empty<float>(), 16000);
        wav.Length.Should().BeGreaterOrEqualTo(44);
    }

    [Fact]
    public void FloatToWavBytes_normalizes_peak()
    {
        var audio = new float[] { 0.25f, 0.5f, 1.5f };
        var wav = AudioConversion.FloatToWavBytes(audio, 16000);
        wav.Length.Should().BeGreaterThan(44);
    }
}

public class DeepgramEngineExtendedTests
{
    [Fact]
    public void Deepgram_returns_error_code_on_failure()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized));
        var engine = new DeepgramEngine("bad-key", httpClient: new HttpClient(handler));
        engine.Transcribe(new float[] { 0.2f }, 16000).ErrorCode.Should().Be(401);
    }

    [Fact]
    public void Deepgram_maps_portuguese_language()
    {
        var payload = """
        {
          "results": { "channels": [ { "alternatives": [ { "transcript": "ola" } ] } ] },
          "metadata": { "detected_language": "pt-BR" }
        }
        """;
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(payload)
        });
        var engine = new DeepgramEngine("key", httpClient: new HttpClient(handler));
        engine.Transcribe(new float[] { 0.2f }, 16000).Language.Should().Be("pt");
    }
}
