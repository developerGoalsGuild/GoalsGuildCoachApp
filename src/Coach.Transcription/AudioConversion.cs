using System.Buffers.Binary;
using System.Text;

namespace Coach.Transcription;

public static class AudioConversion
{
    public static byte[] FloatToWavBytes(ReadOnlySpan<float> audio, int sampleRate)
    {
        if (audio.IsEmpty)
        {
            return CreateEmptyWav(sampleRate);
        }

        var normalized = Normalize(audio);
        var pcm = new byte[normalized.Length * 2];
        for (var i = 0; i < normalized.Length; i++)
        {
            var sample = (short)Math.Clamp(normalized[i] * 32767f, -32768f, 32767f);
            BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(i * 2, 2), sample);
        }

        using var stream = new MemoryStream(44 + pcm.Length);
        using var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true);
        writer.Write(Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(36 + pcm.Length);
        writer.Write(Encoding.ASCII.GetBytes("WAVE"));
        writer.Write(Encoding.ASCII.GetBytes("fmt "));
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(sampleRate);
        writer.Write(sampleRate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write(Encoding.ASCII.GetBytes("data"));
        writer.Write(pcm.Length);
        writer.Write(pcm);
        return stream.ToArray();
    }

    private static float[] Normalize(ReadOnlySpan<float> audio)
    {
        var peak = 0f;
        foreach (var sample in audio)
        {
            peak = Math.Max(peak, Math.Abs(sample));
        }

        var output = new float[audio.Length];
        if (peak <= 0f)
        {
            audio.CopyTo(output);
            return output;
        }

        for (var i = 0; i < audio.Length; i++)
        {
            output[i] = audio[i] / peak;
        }

        return output;
    }

    private static byte[] CreateEmptyWav(int sampleRate)
    {
        using var stream = new MemoryStream(44);
        using var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true);
        writer.Write(Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(36);
        writer.Write(Encoding.ASCII.GetBytes("WAVE"));
        writer.Write(Encoding.ASCII.GetBytes("fmt "));
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(sampleRate);
        writer.Write(sampleRate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write(Encoding.ASCII.GetBytes("data"));
        writer.Write(0);
        return stream.ToArray();
    }
}
