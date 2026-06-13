namespace Coach.Audio;

public static class Resampler
{
    public static float[] ResampleMono(ReadOnlySpan<float> audio, double fromRate, double toRate)
    {
        if (fromRate <= 0 || toRate <= 0)
        {
            return audio.ToArray();
        }

        if ((int)fromRate == (int)toRate || audio.IsEmpty)
        {
            return audio.ToArray();
        }

        var ratio = toRate / fromRate;
        var outLen = Math.Max(1, (int)Math.Round(audio.Length * ratio));
        var output = new float[outLen];
        for (var i = 0; i < outLen; i++)
        {
            var srcPos = i / ratio;
            var left = (int)Math.Floor(srcPos);
            var right = Math.Min(left + 1, audio.Length - 1);
            var frac = srcPos - left;
            var leftValue = audio[left];
            var rightValue = audio[right];
            output[i] = (float)(leftValue + (rightValue - leftValue) * frac);
        }

        return output;
    }
}
