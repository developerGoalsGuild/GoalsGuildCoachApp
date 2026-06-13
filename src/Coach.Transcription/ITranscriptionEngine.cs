namespace Coach.Transcription;

public sealed class TranscriptionResult
{
    public string Text { get; init; } = "";
    public string Language { get; init; } = "en";
    public IReadOnlyList<TranscriptionResultSegment> Segments { get; init; } = [];
    public int? ErrorCode { get; init; }
}

public sealed class TranscriptionResultSegment
{
    public double Start { get; init; }
    public double End { get; init; }
    public string Text { get; init; } = "";
}

public interface ITranscriptionEngine
{
    bool Load();
    TranscriptionResult Transcribe(ReadOnlySpan<float> audio, int sampleRate);
}
