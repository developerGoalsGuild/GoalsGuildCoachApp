using System.Text.Json;

namespace Coach.Transcription;

public sealed class DeepgramEngine : ITranscriptionEngine
{
    private const string ListenUrl = "https://api.deepgram.com/v1/listen";

    private static readonly IReadOnlyDictionary<string, string> LanguageMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["pt"] = "pt-BR",
        ["en"] = "en-US"
    };

    private readonly HttpClient _httpClient;
    private readonly string _apiKey;
    private readonly string _model;
    private readonly string _languageHint;

    public DeepgramEngine(
        string apiKey,
        string model = "nova-2",
        string languageHint = "auto",
        HttpClient? httpClient = null)
    {
        _apiKey = apiKey;
        _model = string.IsNullOrWhiteSpace(model) ? "nova-2" : model;
        _languageHint = languageHint;
        _httpClient = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
    }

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

    private async Task<TranscriptionResult> TranscribeAsync(float[] audio, int sampleRate)
    {
        var wavBytes = AudioConversion.FloatToWavBytes(audio, sampleRate);
        var query = new List<string>
        {
            $"model={Uri.EscapeDataString(_model)}",
            "smart_format=true",
            "punctuate=true"
        };

        if (!string.IsNullOrWhiteSpace(_languageHint) && !string.Equals(_languageHint, "auto", StringComparison.OrdinalIgnoreCase))
        {
            var lang = LanguageMap.TryGetValue(_languageHint, out var mapped) ? mapped : _languageHint;
            query.Add($"language={Uri.EscapeDataString(lang)}");
        }
        else
        {
            query.Add("detect_language=true");
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{ListenUrl}?{string.Join('&', query)}")
        {
            Content = new ByteArrayContent(wavBytes)
        };
        request.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("audio/wav");
        request.Headers.Add("Authorization", $"Token {_apiKey}");

        using var response = await _httpClient.SendAsync(request).ConfigureAwait(false);
        var raw = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            return new TranscriptionResult { ErrorCode = (int)response.StatusCode };
        }

        using var document = JsonDocument.Parse(raw);
        var root = document.RootElement;
        try
        {
            var alt = root.GetProperty("results").GetProperty("channels")[0].GetProperty("alternatives")[0];
            var text = alt.TryGetProperty("transcript", out var textNode) ? textNode.GetString() ?? "" : "";
            var lang = root.GetProperty("metadata").TryGetProperty("detected_language", out var langNode)
                ? langNode.GetString() ?? "en"
                : "en";

            if (lang.StartsWith("pt", StringComparison.OrdinalIgnoreCase))
            {
                lang = "pt";
            }
            else if (lang.StartsWith("en", StringComparison.OrdinalIgnoreCase))
            {
                lang = "en";
            }

            return new TranscriptionResult
            {
                Text = text.Trim(),
                Language = lang,
                Segments = []
            };
        }
        catch
        {
            return new TranscriptionResult();
        }
    }
}
