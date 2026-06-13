namespace Coach.Audio;

internal static class AudioMath
{
    public static float[] Clamp(ReadOnlySpan<float> samples)
    {
        var output = samples.ToArray();
        for (var i = 0; i < output.Length; i++)
        {
            output[i] = Math.Clamp(output[i], -1f, 1f);
        }

        return output;
    }

    public static float[] MonoFromBuffer(ReadOnlySpan<float> samples, int channels)
    {
        if (channels <= 1)
        {
            return samples.ToArray();
        }

        var frames = samples.Length / channels;
        var mono = new float[frames];
        for (var frame = 0; frame < frames; frame++)
        {
            double sum = 0;
            for (var ch = 0; ch < channels; ch++)
            {
                sum += samples[frame * channels + ch];
            }

            mono[frame] = (float)(sum / channels);
        }

        return mono;
    }
}

internal sealed class SampleRing
{
    private readonly List<float> _buffer = [];

    public void Extend(ReadOnlySpan<float> samples)
    {
        if (samples.IsEmpty)
        {
            return;
        }

        foreach (var sample in samples)
        {
            _buffer.Add(sample);
        }
    }

    public float[]? Take(int count)
    {
        if (_buffer.Count < count)
        {
            return null;
        }

        var chunk = _buffer.Take(count).ToArray();
        _buffer.RemoveRange(0, count);
        return chunk;
    }

    public void Clear() => _buffer.Clear();

    public int Count => _buffer.Count;
}
