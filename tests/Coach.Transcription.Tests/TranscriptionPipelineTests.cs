using Coach.Core.Core;
using Coach.Transcription;

namespace Coach.Transcription.Tests;

public class TranscriptionPipelineTests
{
    [Fact]
    public async Task Pipeline_transcribes_speech_and_publishes_segment()
    {
        var bus = new EventBus();
        var published = new List<TranscriptSegment>();
        bus.Subscribe(EventTopics.TranscriptSegment, evt =>
        {
            published.Add((TranscriptSegment)evt.Payload!);
            return Task.CompletedTask;
        });

        var engine = new MockTranscriptionEngine(new TranscriptionResult
        {
            Text = "hello world",
            Language = "en"
        });

        var pipeline = new TranscriptionPipeline(
            bus,
            engine,
            sampleRate: 100,
            blackholeChannelCount: 1,
            segmentDuration: 0.2,
            overlapDuration: 0.0,
            silenceThreshold: 0.001);

        var channel = Channel.CreateUnbounded<PipelineAudioChunk>();
        await pipeline.StartAsync(channel.Reader);
        await channel.Writer.WriteAsync(new PipelineAudioChunk
        {
            Samples = CreateStereoChunk(20, system: 0.2f, mic: 0.05f),
            Channels = 2
        });

        await Task.Delay(300);
        await pipeline.StopAsync();

        Assert.True(engine.LoadCount >= 1);
        Assert.NotEmpty(published);
        Assert.Equal("hello world", published[0].Text);
    }

    [Fact]
    public async Task Pipeline_skips_silence_segments()
    {
        var engine = new MockTranscriptionEngine();
        var pipeline = new TranscriptionPipeline(
            new EventBus(),
            engine,
            sampleRate: 100,
            segmentDuration: 0.2,
            overlapDuration: 0.0);

        var channel = Channel.CreateUnbounded<PipelineAudioChunk>();
        await pipeline.StartAsync(channel.Reader);
        await channel.Writer.WriteAsync(new PipelineAudioChunk
        {
            Samples = new float[20],
            Channels = 1
        });

        await Task.Delay(300);
        await pipeline.StopAsync();

        Assert.Equal(0, engine.TranscribeCount);
    }

    [Fact]
    public async Task Pipeline_drains_backlog_when_queue_exceeds_threshold()
    {
        var slowEngine = new MockTranscriptionEngine(handler: (_, _) =>
        {
            Thread.Sleep(50);
            return new TranscriptionResult { Text = "x", Language = "en" };
        });

        var pipeline = new TranscriptionPipeline(
            new EventBus(),
            slowEngine,
            sampleRate: 50,
            segmentDuration: 0.2,
            overlapDuration: 0.0,
            silenceThreshold: 0.001);

        var channel = Channel.CreateUnbounded<PipelineAudioChunk>();
        await pipeline.StartAsync(channel.Reader);

        for (var i = 0; i < 8; i++)
        {
            await channel.Writer.WriteAsync(new PipelineAudioChunk
            {
                Samples = CreateTone(10, 0.5f),
                Channels = 1
            });
        }

        await Task.Delay(800);
        await pipeline.StopAsync();

        Assert.True(slowEngine.TranscribeCount <= 8);
    }

    [Fact]
    public void Factory_selects_expected_engine_type()
    {
        var local = TranscriptionFactory.Create(new TranscriptionSettings { TranscriptionProvider = "local" });
        var openAi = TranscriptionFactory.Create(new TranscriptionSettings { TranscriptionProvider = "openai" });
        var groq = TranscriptionFactory.Create(new TranscriptionSettings { TranscriptionProvider = "groq" });
        var deepgram = TranscriptionFactory.Create(new TranscriptionSettings { TranscriptionProvider = "deepgram" });

        Assert.IsType<WhisperNetEngine>(local);
        Assert.IsType<CloudWhisperEngine>(openAi);
        Assert.IsType<GroqWhisperEngine>(groq);
        Assert.IsType<DeepgramEngine>(deepgram);
    }

    private static float[] CreateTone(int length, float amplitude)
    {
        var data = new float[length];
        Array.Fill(data, amplitude);
        return data;
    }

    private static float[] CreateStereoChunk(int frames, float system, float mic)
    {
        var data = new float[frames * 2];
        for (var i = 0; i < frames; i++)
        {
            data[i * 2] = system;
            data[i * 2 + 1] = mic;
        }

        return data;
    }
}
