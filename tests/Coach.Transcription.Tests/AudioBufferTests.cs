using Coach.Transcription;

namespace Coach.Transcription.Tests;

public class AudioBufferTests
{
    [Fact]
    public void Feed_emits_segment_when_enough_samples_accumulated()
    {
        var buffer = new AudioBuffer(sampleRate: 100, segmentDuration: 1.0, overlapDuration: 0.1);
        buffer.Feed(CreateTone(100, amplitude: 0.5f));

        Assert.Equal(1, buffer.QueuedSegments);
        var segment = buffer.GetSegmentAsync().AsTask().GetAwaiter().GetResult();
        Assert.Equal(100, segment.Audio.Length);
        Assert.Equal(0, segment.StartTs);
        Assert.Equal(1.0, segment.EndTs, precision: 3);
    }

    [Fact]
    public void DrainOld_removes_oldest_segments()
    {
        var buffer = new AudioBuffer(sampleRate: 10, segmentDuration: 1.0, overlapDuration: 0.0, queueCapacity: 10);
        for (var i = 0; i < 3; i++)
        {
            buffer.Feed(CreateTone(10, amplitude: 0.4f));
        }

        Assert.Equal(3, buffer.QueuedSegments);
        var removed = buffer.DrainOld(2);
        Assert.Equal(2, removed);
        Assert.Equal(1, buffer.QueuedSegments);
    }

    [Fact]
    public void Clear_resets_queue_and_chunks()
    {
        var buffer = new AudioBuffer(sampleRate: 10, segmentDuration: 1.0, overlapDuration: 0.0);
        buffer.Feed(CreateTone(10, amplitude: 0.4f));
        buffer.Clear();
        Assert.Equal(0, buffer.QueuedSegments);
    }

    private static float[] CreateTone(int length, float amplitude)
    {
        var data = new float[length];
        for (var i = 0; i < length; i++)
        {
            data[i] = amplitude;
        }

        return data;
    }
}
