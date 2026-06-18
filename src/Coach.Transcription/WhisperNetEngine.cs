using System.Diagnostics.CodeAnalysis;
using Whisper.net;
using Whisper.net.Ggml;

namespace Coach.Transcription;

public sealed class WhisperNetEngine : ITranscriptionEngine, IAsyncDisposable, IDisposable
{
    private static readonly IReadOnlyDictionary<string, string> LanguageMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["portuguese"] = "pt",
        ["english"] = "en",
        ["pt"] = "pt",
        ["en"] = "en",
        ["auto"] = "auto"
    };

    private readonly string _modelName;
    private readonly string _languageHint;
    private readonly string _modelPath;
    private WhisperFactory? _factory;
    private WhisperProcessor? _processor;
    private bool _loaded;

    public string ModelName => _modelName;
    public string LanguageHint => _languageHint;

    public WhisperNetEngine(string modelName = "base", string languageHint = "auto", string? modelDirectory = null)
    {
        _modelName = modelName;
        _languageHint = languageHint;
        _modelPath = Path.Combine(modelDirectory ?? Path.GetTempPath(), $"ggml-{_modelName}.bin");
    }

    public bool Load()
    {
        if (_loaded)
        {
            return true;
        }

        try
        {
            EnsureModelAsync().GetAwaiter().GetResult();
            _factory = WhisperFactory.FromPath(_modelPath);
            var builder = _factory.CreateBuilder()
                .WithProbabilities();

            if (!string.IsNullOrWhiteSpace(_languageHint) && !string.Equals(_languageHint, "auto", StringComparison.OrdinalIgnoreCase))
            {
                builder.WithLanguage(_languageHint);
            }
            else
            {
                builder.WithLanguageDetection();
            }

            _processor = builder.Build();
            _loaded = true;
            return true;
        }
        catch
        {
            _loaded = false;
            return false;
        }
    }

    public TranscriptionResult Transcribe(ReadOnlySpan<float> audio, int sampleRate)
    {
        if (!_loaded && !Load())
        {
            return new TranscriptionResult();
        }

        if (_processor is null)
        {
            return new TranscriptionResult();
        }

        var normalized = Normalize(audio);
        var segments = new List<TranscriptionResultSegment>();
        var textParts = new List<string>();
        string language = "en";

        try
        {
            foreach (var segment in CollectSegmentsAsync(normalized).GetAwaiter().GetResult())
            {
                language = segment.Language ?? language;
                var segmentText = segment.Text.Trim();
                if (!string.IsNullOrWhiteSpace(segmentText))
                {
                    textParts.Add(segmentText);
                    segments.Add(new TranscriptionResultSegment
                    {
                        Start = segment.Start.TotalSeconds,
                        End = segment.End.TotalSeconds,
                        Text = segmentText
                    });
                }
            }
        }
        catch
        {
            return new TranscriptionResult();
        }

        var mappedLanguage = LanguageMap.TryGetValue(language, out var mapped) ? mapped : language;
        return new TranscriptionResult
        {
            Text = string.Join(' ', textParts).Trim(),
            Language = mappedLanguage,
            Segments = segments
        };
    }

    public void Dispose()
    {
        _processor?.Dispose();
        _factory?.Dispose();
    }

    public ValueTask DisposeAsync()
    {
        Dispose();
        return ValueTask.CompletedTask;
    }

    [ExcludeFromCodeCoverage]
    private async Task EnsureModelAsync()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_modelPath)!);

        if (File.Exists(_modelPath))
            return;

        var legacyPath = Path.Combine(Path.GetTempPath(), $"ggml-{_modelName}.bin");
        if (File.Exists(legacyPath))
        {
            try
            {
                File.Copy(legacyPath, _modelPath, overwrite: false);
                if (File.Exists(_modelPath))
                    return;
            }
            catch
            {
            }
        }

        var ggmlType = ResolveGgmlType(_modelName);
        await using var modelStream = await WhisperGgmlDownloader.GetGgmlModelAsync(ggmlType);
        await using var fileStream = File.Create(_modelPath);
        await modelStream.CopyToAsync(fileStream);
    }

    private static GgmlType ResolveGgmlType(string modelName)
    {
        if (Enum.TryParse<GgmlType>(modelName, ignoreCase: true, out var parsed))
        {
            return parsed;
        }

        return modelName.ToLowerInvariant() switch
        {
            "large-v3-turbo" or "large-v3-turbo-q4" => GgmlType.LargeV3,
            "large-v3" or "large-v3-q4" => GgmlType.LargeV3,
            "large-v2" or "large-v2-q4" => GgmlType.LargeV2,
            "medium" or "medium-q4" => GgmlType.Medium,
            "small" or "small-q4" => GgmlType.Small,
            "tiny" or "tiny-q4" => GgmlType.Tiny,
            _ => GgmlType.Base
        };
    }

    private async Task<List<SegmentData>> CollectSegmentsAsync(float[] normalized)
    {
        var collected = new List<SegmentData>();
        if (_processor is null)
        {
            return collected;
        }

        await foreach (var segment in _processor.ProcessAsync(normalized))
        {
            collected.Add(segment);
        }

        return collected;
    }

    private static float[] Normalize(ReadOnlySpan<float> audio)
    {
        var peak = 0f;
        foreach (var sample in audio)
        {
            peak = Math.Max(peak, Math.Abs(sample));
        }

        var output = audio.ToArray();
        if (peak <= 0f)
        {
            return output;
        }

        for (var i = 0; i < output.Length; i++)
        {
            output[i] /= peak;
        }

        return output;
    }
}
