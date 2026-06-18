using NAudio.Wave;

namespace Coach.Audio;

public static class WavSampleReader
{
    public static float[] ReadMono(string wavPath, int targetSampleRate = 16000)
    {
        if (!File.Exists(wavPath))
            return [];

        using var reader = new AudioFileReader(wavPath);
        var samples = new List<float>();
        var buffer = new float[reader.WaveFormat.SampleRate];
        int read;
        while ((read = reader.Read(buffer, 0, buffer.Length)) > 0)
            samples.AddRange(buffer.AsSpan(0, read).ToArray());

        if (samples.Count == 0)
            return [];

        var mono = reader.WaveFormat.Channels > 1
            ? AudioMath.MonoFromBuffer(samples.ToArray(), reader.WaveFormat.Channels)
            : samples.ToArray();

        return reader.WaveFormat.SampleRate == targetSampleRate
            ? mono
            : Resample(mono, reader.WaveFormat.SampleRate, targetSampleRate);
    }

    private static float[] Resample(float[] input, int fromRate, int toRate)
    {
        if (fromRate == toRate)
            return input;

        var ratio = (double)fromRate / toRate;
        var outputLen = (int)(input.Length / ratio);
        if (outputLen <= 0)
            return [];

        var output = new float[outputLen];
        for (var i = 0; i < outputLen; i++)
        {
            var src = i * ratio;
            var idx = (int)src;
            var frac = src - idx;
            var a = input[Math.Min(idx, input.Length - 1)];
            var b = input[Math.Min(idx + 1, input.Length - 1)];
            output[i] = (float)(a + (b - a) * frac);
        }

        return output;
    }
}
