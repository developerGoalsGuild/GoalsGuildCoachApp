using System.Net;
using Coach.Transcription;

namespace Coach.Transcription.Tests;

public class CloudEngineTests
{
    [Fact]
    public void OpenAi_engine_parses_success_response()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"text":"hello","language":"en"}""")
        });
        var engine = new CloudWhisperEngine("key", httpClient: new HttpClient(handler));
        var result = engine.Transcribe(new float[] { 0.5f, 0.5f }, 16000);
        Assert.Equal("hello", result.Text);
        Assert.Equal("en", result.Language);
    }

    [Fact]
    public void OpenAi_engine_returns_error_code_on_failure()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized));
        var engine = new CloudWhisperEngine("bad", httpClient: new HttpClient(handler));
        var result = engine.Transcribe(new float[] { 0.5f }, 16000);
        Assert.Equal(401, result.ErrorCode);
    }

    [Fact]
    public void Deepgram_engine_parses_transcript()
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
        var result = engine.Transcribe(new float[] { 0.2f }, 16000);
        Assert.Equal("ola", result.Text);
        Assert.Equal("pt", result.Language);
    }

    [Fact]
    public void Groq_engine_parses_success_response()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"text":"groq","language":"en"}""")
        });
        var engine = new GroqWhisperEngine("key", httpClient: new HttpClient(handler));
        Assert.Equal("groq", engine.Transcribe(new float[] { 0.5f }, 16000).Text);
    }

    [Fact]
    public void Factory_unknown_provider_falls_back_to_local()
    {
        var engine = TranscriptionFactory.Create(new TranscriptionSettings { TranscriptionProvider = "unknown" });
        Assert.IsType<WhisperNetEngine>(engine);
    }
}

internal sealed class StubHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

    public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) => _responder = responder;

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        Task.FromResult(_responder(request));
}
