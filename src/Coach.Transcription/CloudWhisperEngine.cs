using System.Net.Http.Headers;
using System.Text.Json;

namespace Coach.Transcription;

public class CloudWhisperEngine : ITranscriptionEngine
{
    private const string DefaultOpenAiBaseUrl = "https://api.openai.com/v1";

    private readonly HttpClient _httpClient;
    private readonly string _apiKey;
    private readonly string _model;
    private readonly string _languageHint;
    private readonly string _baseUrl;

    public CloudWhisperEngine(
        string apiKey,
        string model = "whisper-1",
        string languageHint = "auto",
        string baseUrl = DefaultOpenAiBaseUrl,
        HttpClient? httpClient = null)
    {
        _apiKey = apiKey;
        _model = string.IsNullOrWhiteSpace(model) ? "whisper-1" : model;
        _languageHint = languageHint;
        _baseUrl = (string.IsNullOrWhiteSpace(baseUrl) ? DefaultOpenAiBaseUrl : baseUrl).TrimEnd('/');
        _httpClient = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
    }

    public string BaseUrl => _baseUrl;

    public bool Load() => true;

    public TranscriptionResult Transcribe(ReadOnlySpan<float> audio, int sampleRate)
    {
        try
        {
            return TranscribeAsync(audio.ToArray(), sampleRate).GetAwaiter().GetResult();
        }
        catch
        {
            return new TranscriptionResult();
        }
    }

    protected virtual async Task<TranscriptionResult> TranscribeAsync(float[] audio, int sampleRate)
    {
        var wavBytes = AudioConversion.FloatToWavBytes(audio, sampleRate);
        using var content = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(wavBytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("audio/wav");
        content.Add(fileContent, "file", "audio.wav");
        content.Add(new StringContent(_model), "model");
        content.Add(new StringContent("verbose_json"), "response_format");
        if (!string.IsNullOrWhiteSpace(_languageHint) && !string.Equals(_languageHint, "auto", StringComparison.OrdinalIgnoreCase))
        {
            content.Add(new StringContent(_languageHint), "language");
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{_baseUrl}/audio/transcriptions")
        {
            Content = content
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);

        using var response = await _httpClient.SendAsync(request).ConfigureAwait(false);
        var raw = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            return new TranscriptionResult { ErrorCode = (int)response.StatusCode };
        }

        using var document = JsonDocument.Parse(raw);
        var root = document.RootElement;
        var text = root.TryGetProperty("text", out var textNode) ? textNode.GetString() ?? "" : "";
        var language = root.TryGetProperty("language", out var langNode) ? langNode.GetString() ?? "en" : "en";
        return new TranscriptionResult
        {
            Text = text.Trim(),
            Language = language,
            Segments = []
        };
    }
}

public sealed class GroqWhisperEngine : CloudWhisperEngine
{
    private const string GroqBaseUrl = "https://api.groq.com/openai/v1";

    public GroqWhisperEngine(
        string apiKey,
        string model = "whisper-large-v3-turbo",
        string languageHint = "auto",
        HttpClient? httpClient = null)
        : base(apiKey, string.IsNullOrWhiteSpace(model) ? "whisper-large-v3-turbo" : model, languageHint, GroqBaseUrl, httpClient)
    {
    }
}
