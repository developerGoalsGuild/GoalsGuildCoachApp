namespace Coach.Transcription;

public sealed class MockTranscriptionEngine : ITranscriptionEngine
{
    private readonly Func<float[], int, TranscriptionResult>? _handler;
    private readonly TranscriptionResult _defaultResult;
    public int LoadCount { get; private set; }
    public int TranscribeCount { get; private set; }

    public MockTranscriptionEngine(
        TranscriptionResult? defaultResult = null,
        Func<float[], int, TranscriptionResult>? handler = null)
    {
        _defaultResult = defaultResult ?? new TranscriptionResult
        {
            Text = "mock transcript",
            Language = "en"
        };
        _handler = handler;
    }

    public bool Load()
    {
        LoadCount++;
        return true;
    }

    public TranscriptionResult Transcribe(ReadOnlySpan<float> audio, int sampleRate)
    {
        TranscribeCount++;
        return _handler?.Invoke(audio.ToArray(), sampleRate) ?? _defaultResult;
    }
}
