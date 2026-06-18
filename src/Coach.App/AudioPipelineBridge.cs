using System.Threading.Channels;
using Coach.Audio;
using Coach.Transcription;

namespace Coach.App;

public sealed class AudioPipelineBridge : IAsyncDisposable
{
    private readonly Channel<PipelineAudioChunk> _pipelineChannel;
    private readonly CancellationTokenSource _cts = new();
    private Task? _bridgeTask;

    public AudioPipelineBridge()
    {
        _pipelineChannel = Channel.CreateBounded<PipelineAudioChunk>(new BoundedChannelOptions(200)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = true
        });

        var frameChannel = Channel.CreateBounded<AudioFrame>(new BoundedChannelOptions(200)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false
        });
        FrameWriter = frameChannel.Writer;
        _bridgeTask = Task.Run(() => BridgeLoopAsync(frameChannel.Reader, _cts.Token));
    }

    public ChannelWriter<AudioFrame> FrameWriter { get; }
    public ChannelReader<PipelineAudioChunk> PipelineReader => _pipelineChannel.Reader;

    private async Task BridgeLoopAsync(ChannelReader<AudioFrame> frameReader, CancellationToken cancellationToken)
    {
        await foreach (var frame in frameReader.ReadAllAsync(cancellationToken))
        {
            await _pipelineChannel.Writer.WriteAsync(new PipelineAudioChunk
            {
                Samples = frame.Samples,
                Channels = frame.Channels
            }, cancellationToken);
        }
    }

    public async ValueTask DisposeAsync()
    {
        FrameWriter.TryComplete();
        await _cts.CancelAsync();
        _pipelineChannel.Writer.TryComplete();
        if (_bridgeTask is not null)
        {
            try
            {
                await _bridgeTask;
            }
            catch (OperationCanceledException)
            {
            }
        }

        _cts.Dispose();
    }
}
