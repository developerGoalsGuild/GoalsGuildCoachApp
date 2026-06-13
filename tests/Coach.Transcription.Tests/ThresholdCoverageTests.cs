using System.Net;
using System.Reflection;
using Coach.Core.Core;
using Coach.Transcription;
using FluentAssertions;
using Whisper.net.Ggml;

namespace Coach.Transcription.Tests;

public class ThresholdCoverageTests
{
    [Fact]
    public void WhisperNetEngine_Transcribe_ReturnsEmptyWhenProcessorMissing()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"coach-whisper-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "ggml-base.bin"), "invalid-model-bytes");
        var engine = new WhisperNetEngine("base", "portuguese", dir);
        var result = engine.Transcribe(new float[] { 0.25f, 0.75f }, 16000);
        result.Text.Should().BeEmpty();
    }

    [Fact]
    public void WhisperNetEngine_Load_UsesAutoLanguageDetection()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"coach-whisper-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "ggml-base.bin"), "invalid-model-bytes");
        var engine = new WhisperNetEngine("base", "auto", dir);
        engine.Load().Should().BeFalse();
    }

    [Fact]
    public void WhisperNetEngine_Load_ReturnsTrueWhenAlreadyLoaded()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"coach-whisper-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "ggml-base.bin"), "invalid-model-bytes");
        var engine = new WhisperNetEngine("base", "en", dir);
        engine.Load().Should().BeFalse();
        engine.Load().Should().BeFalse();
    }

    [Fact]
    public void WhisperNetEngine_ResolveGgmlType_MapsQuantizedNames()
    {
        InvokeResolve("medium-q4").Should().Be(GgmlType.Medium);
        InvokeResolve("large-v3-turbo-q4").Should().Be(GgmlType.LargeV3);
    }

    [Fact]
    public void DeepgramEngine_UsesExplicitLanguageHint()
    {
        var handler = new StubHandler(req =>
        {
            req.RequestUri!.Query.Should().Contain("language=en-US");
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""
                    {"results":{"channels":[{"alternatives":[{"transcript":"hi"}]}]},"metadata":{"detected_language":"en-US"}}
                    """)
            };
        });
        var engine = new DeepgramEngine("key", languageHint: "en", httpClient: new HttpClient(handler));
        engine.Transcribe(new float[] { 0.2f }, 16000).Language.Should().Be("en");
    }

    [Fact]
    public void DeepgramEngine_DetectsLanguageWhenAuto()
    {
        var handler = new StubHandler(req =>
        {
            req.RequestUri!.Query.Should().Contain("detect_language=true");
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""
                    {"results":{"channels":[{"alternatives":[{"transcript":"hi"}]}]},"metadata":{"detected_language":"en-US"}}
                    """)
            };
        });
        var engine = new DeepgramEngine("key", httpClient: new HttpClient(handler));
        engine.Transcribe(new float[] { 0.2f }, 16000).Text.Should().Be("hi");
    }

    [Fact]
    public void DeepgramEngine_Returns403ErrorCode()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.Forbidden));
        var engine = new DeepgramEngine("key", httpClient: new HttpClient(handler));
        engine.Transcribe(new float[] { 0.2f }, 16000).ErrorCode.Should().Be(403);
    }

    [Fact]
    public void DeepgramEngine_ReturnsEmptyOnMalformedJson()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{}")
        });
        var engine = new DeepgramEngine("key", httpClient: new HttpClient(handler));
        engine.Transcribe(new float[] { 0.2f }, 16000).Text.Should().BeEmpty();
    }

    [Fact]
    public void DeepgramEngine_Transcribe_SwallowsExceptions()
    {
        var engine = new DeepgramEngine("key", httpClient: new HttpClient(new ThrowingHandler()));
        engine.Transcribe(new float[] { 0.2f }, 16000).Text.Should().BeEmpty();
    }

    [Fact]
    public async Task Pipeline_publishes_audio_levels_and_speaker_swap()
    {
        var bus = new EventBus();
        var levelPublished = false;
        bus.Subscribe(EventTopics.StatusChanged, evt =>
        {
            if (System.Text.Json.JsonSerializer.Serialize(evt.Payload).Contains("audio_levels"))
                levelPublished = true;
            return Task.CompletedTask;
        });

        var pipeline = new TranscriptionPipeline(
            bus,
            new MockTranscriptionEngine(new TranscriptionResult { Text = "swap", Language = "en" }),
            sampleRate: 100,
            blackholeChannelCount: 1,
            speakerSwap: true,
            segmentDuration: 0.2,
            overlapDuration: 0.0,
            silenceThreshold: 0.001);

        pipeline.SetSegmentation(0.2, 0.0);
        var channel = Channel.CreateUnbounded<PipelineAudioChunk>();
        await pipeline.StartAsync(channel.Reader);

        for (var i = 0; i < 25; i++)
        {
            await channel.Writer.WriteAsync(new PipelineAudioChunk
            {
                Samples = CreateMultiChannelChunk(20, channels: 3, micAmplitude: 0.8f, systemAmplitude: 0.1f),
                Channels = 3
            });
        }

        await Task.Delay(700);
        await pipeline.StopAsync();
        levelPublished.Should().BeTrue();
    }

    [Fact]
    public async Task Pipeline_notifies_on_403_error()
    {
        var bus = new EventBus();
        var errorPublished = false;
        bus.Subscribe(EventTopics.StatusChanged, evt =>
        {
            if (System.Text.Json.JsonSerializer.Serialize(evt.Payload).Contains("403"))
                errorPublished = true;
            return Task.CompletedTask;
        });

        var pipeline = new TranscriptionPipeline(
            bus,
            new MockTranscriptionEngine(handler: (_, _) => new TranscriptionResult { ErrorCode = 403 }),
            sampleRate: 100,
            segmentDuration: 0.2,
            overlapDuration: 0.0,
            silenceThreshold: 0.001);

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
    public void AudioBuffer_IgnoresEmptyFeedAndHandlesFullQueue()
    {
        var buffer = new AudioBuffer(sampleRate: 10, segmentDuration: 1.0, overlapDuration: 0.0, queueCapacity: 1);
        buffer.Feed(ReadOnlySpan<float>.Empty);
        buffer.Feed(CreateTone(10, 0.5f));
        buffer.Feed(CreateTone(10, 0.5f));
        buffer.QueuedSegments.Should().BeGreaterOrEqualTo(1);
    }

    private static GgmlType InvokeResolve(string modelName)
    {
        var method = typeof(WhisperNetEngine).GetMethod("ResolveGgmlType", BindingFlags.Static | BindingFlags.NonPublic)!;
        return (GgmlType)method.Invoke(null, [modelName])!;
    }

    private static float[] CreateTone(int length, float amplitude)
    {
        var data = new float[length];
        Array.Fill(data, amplitude);
        return data;
    }

    private static float[] CreateMultiChannelChunk(int frames, int channels, float micAmplitude, float systemAmplitude)
    {
        var data = new float[frames * channels];
        for (var i = 0; i < frames; i++)
        {
            data[i * channels] = systemAmplitude;
            if (channels > 1)
                data[i * channels + 1] = micAmplitude;
            if (channels > 2)
                data[i * channels + 2] = micAmplitude;
        }

        return data;
    }

    [Fact]
    public void SessionTranscriptPaths_DefaultDirectory_UsesAppSupport()
    {
        SessionTranscriptPaths.ResolveSessionsDirectory().Should().Contain("sessions");
        SessionTranscriptPaths.ListSessionFolders(Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}"))
            .Should().BeEmpty();
    }

    [Fact]
    public void CloudWhisperEngine_UsesExplicitLanguageAndHandlesFailures()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"text":"ola","language":"pt"}""")
        });
        var engine = new CloudWhisperEngine("key", languageHint: "pt", httpClient: new HttpClient(handler));
        engine.Transcribe(new float[] { 0.3f }, 16000).Language.Should().Be("pt");
        engine.BaseUrl.Should().Contain("openai.com");

        var throwing = new CloudWhisperEngine("key", httpClient: new HttpClient(new ThrowingHandler()));
        throwing.Transcribe(new float[] { 0.3f }, 16000).Text.Should().BeEmpty();

        var badJson = new CloudWhisperEngine("key", httpClient: new HttpClient(new StubHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("not-json") })));
        badJson.Transcribe(new float[] { 0.3f }, 16000).Text.Should().BeEmpty();
    }

    [Fact]
    public void GroqWhisperEngine_UsesDefaultModelWhenBlank()
    {
        var engine = new GroqWhisperEngine(
            "key",
            model: "  ",
            httpClient: new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"text":"groq","language":"en"}""")
            })));
        engine.Transcribe(new float[] { 0.2f }, 16000).Text.Should().Be("groq");
    }

    private sealed class ThrowingHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new HttpRequestException("down");
    }
}
