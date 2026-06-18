using System.Threading.Channels;

namespace Coach.Transcription;

public sealed class BufferedSegment
{
    public required float[] Audio { get; init; }
    public required double StartTs { get; init; }
    public required double EndTs { get; init; }
}

public sealed class AudioBuffer
{
    private readonly List<float[]> _chunks = [];
    private readonly Channel<BufferedSegment> _segmentQueue;
    private int _totalSamples;
    private double _lastSegmentStart;

    public AudioBuffer(
        int sampleRate = 16000,
        double segmentDuration = 3.0,
        double overlapDuration = 0.5,
        int queueCapacity = 20)
    {
        SampleRate = sampleRate;
        SegmentDuration = segmentDuration;
        OverlapDuration = overlapDuration;
        SegmentSamples = (int)(sampleRate * segmentDuration);
        OverlapSamples = (int)(sampleRate * overlapDuration);
        _segmentQueue = Channel.CreateBounded<BufferedSegment>(new BoundedChannelOptions(queueCapacity)
        {
            FullMode = BoundedChannelFullMode.Wait
        });
    }

    public int SampleRate { get; }
    public double SegmentDuration { get; }
    public double OverlapDuration { get; }
    public int SegmentSamples { get; }
    public int OverlapSamples { get; }

    public int QueuedSegments => _segmentQueue.Reader.Count;

    public void Feed(ReadOnlySpan<float> chunk)
    {
        if (chunk.IsEmpty)
        {
            return;
        }

        var copy = chunk.ToArray();
        _chunks.Add(copy);
        _totalSamples += copy.Length;
        TryEmitSegment();
    }

    public void Complete() => _segmentQueue.Writer.TryComplete();

    public async ValueTask<BufferedSegment> GetSegmentAsync(CancellationToken cancellationToken = default) =>
        await _segmentQueue.Reader.ReadAsync(cancellationToken);

    public void Clear()
    {
        _chunks.Clear();
        _totalSamples = 0;
        _lastSegmentStart = 0;
        while (_segmentQueue.Reader.TryRead(out _))
        {
        }
    }

    public int DrainOld(int count)
    {
        var removed = 0;
        for (var i = 0; i < count; i++)
        {
            if (!_segmentQueue.Reader.TryRead(out _))
            {
                break;
            }

            removed++;
        }

        return removed;
    }

    private void TryEmitSegment()
    {
        if (_totalSamples < SegmentSamples)
        {
            return;
        }

        var allData = ConcatenateChunks();
        if (allData.Length < SegmentSamples)
        {
            return;
        }

        var segment = allData.AsSpan(0, SegmentSamples).ToArray();
        if (allData.Length > SegmentSamples - OverlapSamples)
        {
            var keep = allData.AsSpan(SegmentSamples - OverlapSamples).ToArray();
            _chunks.Clear();
            _chunks.Add(keep);
            _totalSamples = keep.Length;
        }
        else
        {
            _chunks.Clear();
            _totalSamples = 0;
        }

        var startTs = _lastSegmentStart;
        var endTs = startTs + SegmentSamples / (double)SampleRate;
        _lastSegmentStart = endTs - OverlapSamples / (double)SampleRate;

        var entry = new BufferedSegment
        {
            Audio = segment,
            StartTs = startTs,
            EndTs = endTs
        };

        if (!_segmentQueue.Writer.TryWrite(entry))
        {
            if (_segmentQueue.Reader.TryRead(out _))
            {
                _segmentQueue.Writer.TryWrite(entry);
            }
        }
    }

    private float[] ConcatenateChunks()
    {
        var total = _chunks.Sum(c => c.Length);
        var result = new float[total];
        var offset = 0;
        foreach (var chunk in _chunks)
        {
            chunk.CopyTo(result.AsSpan(offset));
            offset += chunk.Length;
        }

        return result;
    }
}
