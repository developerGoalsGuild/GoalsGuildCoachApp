using System.Threading.Channels;
using System.Threading.Channels;
using Coach.Core.Core;

namespace Coach.Transcription;

public sealed class TranscriptionPipeline
{
    public const double DefaultSilenceThreshold = 0.005;
    public const double MinSpeechFraction = 0.1;
    public const int CatchUpThreshold = 5;

    private readonly EventBus _eventBus;
    private ITranscriptionEngine _engine;
    private readonly int _sampleRate;
    private readonly double _silenceThreshold;
    private readonly int _blackholeChannelCount;
    private readonly bool _micOnlyMode;
    private bool _speakerSwap;
    private readonly Queue<(double BhRms, double MicRms)> _speakerWindow = new();
    private readonly int _speakerWindowSize = 30;

    private AudioBuffer _buffer;
    private double _segmentDuration;
    private double _overlapDuration;
    private ChannelReader<PipelineAudioChunk>? _audioReader;
    private CancellationTokenSource? _cts;
    private Task? _feederTask;
    private Task? _processorTask;
    private MeetingSession? _session;
    private int _levelChunkCount;
    private int _silenceDropCount;
    private bool _apiErrorNotified;

    public TranscriptionPipeline(
        EventBus eventBus,
        ITranscriptionEngine engine,
        int sampleRate = 16000,
        int blackholeChannelCount = 2,
        bool speakerSwap = false,
        double silenceThreshold = DefaultSilenceThreshold,
        bool micOnlyMode = false,
        double segmentDuration = 3.0,
        double overlapDuration = 0.5)
    {
        _eventBus = eventBus;
        _engine = engine;
        _sampleRate = sampleRate;
        _blackholeChannelCount = blackholeChannelCount;
        _speakerSwap = speakerSwap;
        _silenceThreshold = silenceThreshold;
        _micOnlyMode = micOnlyMode;
        _segmentDuration = segmentDuration;
        _overlapDuration = overlapDuration;
        _buffer = CreateBuffer();
    }

    public void SetSession(MeetingSession session) => _session = session;

    public void SetSpeakerSwap(bool enabled)
    {
        _speakerSwap = enabled;
    }

    public void SetSegmentation(double segmentDuration, double overlapDuration)
    {
        _segmentDuration = segmentDuration;
        _overlapDuration = overlapDuration;
        _buffer = CreateBuffer();
    }

    public void SetEngine(ITranscriptionEngine engine)
    {
        _engine = engine;
        _apiErrorNotified = false;
    }

    public async Task StartAsync(ChannelReader<PipelineAudioChunk> audioReader, CancellationToken cancellationToken = default)
    {
        _audioReader = audioReader;
        _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _buffer.Clear();
        _levelChunkCount = 0;
        _silenceDropCount = 0;
        _apiErrorNotified = false;
        _speakerWindow.Clear();

        var loaded = await Task.Run(() => _engine.Load(), _cts.Token);

        if (!loaded)
        {
            await _eventBus.PublishAsync(
                EventTopics.StatusChanged,
                new Dictionary<string, object>
                {
                    ["status"] = "error",
                    ["detail"] = "Speech-to-text engine failed to load. Check Settings → Speech-to-text."
                },
                _cts.Token);
        }

        _feederTask = Task.Run(() => FeederLoopAsync(_cts.Token), _cts.Token);
        _processorTask = Task.Run(() => ProcessorLoopAsync(_cts.Token), _cts.Token);
    }

    public async Task StopAsync()
    {
        if (_cts is null)
        {
            return;
        }

        _buffer.Complete();

        await _cts.CancelAsync();
        await WaitTaskAsync(_feederTask, TimeSpan.FromSeconds(3));
        await WaitTaskAsync(_processorTask, TimeSpan.FromSeconds(3));

        _cts.Dispose();
        _cts = null;
        _feederTask = null;
        _processorTask = null;
    }

    private static async Task WaitTaskAsync(Task? task, TimeSpan timeout)
    {
        if (task is null)
            return;

        try
        {
            await task.WaitAsync(timeout).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
        }
        catch (OperationCanceledException)
        {
        }
    }

    private AudioBuffer CreateBuffer() =>
        new(_sampleRate, _segmentDuration, _overlapDuration);

    private async Task FeederLoopAsync(CancellationToken cancellationToken)
    {
        if (_audioReader is null)
        {
            return;
        }

        await foreach (var raw in _audioReader.ReadAllAsync(cancellationToken))
        {
            var bhRms = 0.0;
            var micRms = 0.0;
            float[] mono;

            if (raw.Channels > 1 && raw.Channels > _blackholeChannelCount && _blackholeChannelCount > 0)
            {
                bhRms = ComputeSideRms(raw.Samples, raw.Channels, 0, _blackholeChannelCount);
                micRms = ComputeSideRms(raw.Samples, raw.Channels, _blackholeChannelCount, raw.Channels - _blackholeChannelCount);
                EnqueueSpeakerSample(bhRms, micRms);
                mono = MixToMono(raw.Samples, raw.Channels);
            }
            else if (raw.Channels > 1)
            {
                mono = MixToMono(raw.Samples, raw.Channels);
                bhRms = ComputeRms(mono);
            }
            else
            {
                mono = raw.Samples;
                bhRms = ComputeRms(mono);
            }

            _buffer.Feed(mono);
            _levelChunkCount++;
            if (_levelChunkCount % 20 == 0)
            {
                await _eventBus.PublishAsync(
                    EventTopics.StatusChanged,
                    new Dictionary<string, object>
                    {
                        ["status"] = "audio_levels",
                        ["bh_rms"] = bhRms,
                        ["mic_rms"] = micRms
                    },
                    cancellationToken);
            }
        }
    }

    private async Task ProcessorLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            BufferedSegment segmentData;
            try
            {
                segmentData = await _buffer.GetSegmentAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ChannelClosedException)
            {
                break;
            }

            var backlog = _buffer.QueuedSegments;
            if (backlog > CatchUpThreshold)
            {
                _buffer.DrainOld(backlog - 2);
            }

            if (!HasSpeech(segmentData.Audio))
            {
                _silenceDropCount++;
                continue;
            }

            await _eventBus.PublishAsync(
                EventTopics.StatusChanged,
                new Dictionary<string, object> { ["status"] = "transcribing", ["transcribing"] = true },
                cancellationToken);

            TranscriptionResult result;
            try
            {
                result = await Task.Run(
                    () => _engine.Transcribe(segmentData.Audio, _sampleRate),
                    cancellationToken);
            }
            finally
            {
                await _eventBus.PublishAsync(
                    EventTopics.StatusChanged,
                    new Dictionary<string, object> { ["status"] = "live", ["transcribing"] = false },
                    cancellationToken);
            }

            if (result.ErrorCode is 401 or 403 && !_apiErrorNotified)
            {
                _apiErrorNotified = true;
                await _eventBus.PublishAsync(
                    EventTopics.StatusChanged,
                    new Dictionary<string, object>
                    {
                        ["status"] = "error",
                        ["detail"] = $"API key invalid or access denied ({result.ErrorCode}). Check Settings → API Keys."
                    },
                    cancellationToken);
            }

            var text = result.Text.Trim();
            if (string.IsNullOrWhiteSpace(text))
            {
                continue;
            }

            var segment = new TranscriptSegment
            {
                Text = text,
                StartTs = segmentData.StartTs,
                EndTs = segmentData.EndTs,
                Language = result.Language,
                Speaker = DetermineSpeaker()
            };

            _session?.AddSegment(segment);
            _session?.PersistTranscriptSnapshot();
            await _eventBus.PublishAsync(EventTopics.TranscriptSegment, segment, cancellationToken);
            await _eventBus.PublishAsync(EventTopics.TranscriptUpdated, segment, cancellationToken);
        }
    }

    private void EnqueueSpeakerSample(double bhRms, double micRms)
    {
        _speakerWindow.Enqueue((bhRms, micRms));
        while (_speakerWindow.Count > _speakerWindowSize)
        {
            _speakerWindow.Dequeue();
        }
    }

    private bool HasSpeech(float[] audio)
    {
        var energy = ComputeRms(audio);
        if (energy < _silenceThreshold)
        {
            return false;
        }

        var above = audio.Count(sample => Math.Abs(sample) > _silenceThreshold);
        return above / (double)audio.Length > MinSpeechFraction;
    }

    private string DetermineSpeaker()
    {
        if (_micOnlyMode)
        {
            return "me";
        }

        if (_speakerWindow.Count == 0)
        {
            return "other";
        }

        var bhTotal = _speakerWindow.Sum(s => s.BhRms);
        var micTotal = _speakerWindow.Sum(s => s.MicRms);
        if (_speakerSwap)
        {
            (bhTotal, micTotal) = (micTotal, bhTotal);
        }

        var ratio = micTotal / (bhTotal + 1e-8);
        return ratio >= 1.5 ? "me" : "other";
    }

    private static double ComputeRms(ReadOnlySpan<float> audio)
    {
        if (audio.IsEmpty)
        {
            return 0;
        }

        double sum = 0;
        foreach (var sample in audio)
        {
            sum += sample * sample;
        }

        return Math.Sqrt(sum / audio.Length);
    }

    private static double ComputeSideRms(float[] samples, int channels, int channelStart, int channelCount)
    {
        if (samples.Length == 0 || channelCount <= 0)
        {
            return 0;
        }

        var frames = samples.Length / channels;
        double sum = 0;
        var count = 0;
        for (var frame = 0; frame < frames; frame++)
        {
            for (var ch = channelStart; ch < channelStart + channelCount; ch++)
            {
                var sample = samples[frame * channels + ch];
                sum += sample * sample;
                count++;
            }
        }

        return count == 0 ? 0 : Math.Sqrt(sum / count);
    }

    private static float[] MixToMono(float[] samples, int channels)
    {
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

public sealed class PipelineAudioChunk
{
    public required float[] Samples { get; init; }
    public int Channels { get; init; } = 1;
}
