using Coach.Audio;

namespace Coach.Transcription;

public static class WavTranscriptionHelper
{
    public static string TranscribeFile(string wavPath, ITranscriptionEngine engine, int sampleRate = 16000)
    {
        if (!File.Exists(wavPath))
            return string.Empty;

        var audio = WavSampleReader.ReadMono(wavPath, sampleRate);
        if (audio.Length == 0)
            return string.Empty;

        if (!engine.Load())
            return string.Empty;

        var result = engine.Transcribe(audio, sampleRate);
        return result.Text.Trim();
    }
}
