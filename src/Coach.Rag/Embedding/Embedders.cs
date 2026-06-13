using System.Net.Http.Json;
using Coach.Core.Config;
using Coach.Core.Core;
using Coach.Mlx;
using Coach.Mlx.Lm;
using Coach.Rag.Storage;

namespace Coach.Rag.Embedding;

public interface IEmbedder
{
    int EmbeddingDim { get; }
    Task<float[]> EmbedAsync(string text, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<float[]>> EmbedBatchAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken = default);
}

public sealed class OllamaEmbedder : IEmbedder
{
    private readonly HttpClient _httpClient;
    private readonly string _baseUrl;
    private readonly string _model;
    private readonly EventBus? _eventBus;
    private int? _dim;
    private bool _failureNotified;

    public OllamaEmbedder(HttpClient httpClient, string baseUrl, string model = "nomic-embed-text", EventBus? eventBus = null)
    {
        _httpClient = httpClient;
        _baseUrl = baseUrl.TrimEnd('/');
        _model = model;
        _eventBus = eventBus;
    }

    public int EmbeddingDim => _dim ?? 768;

    public async Task<float[]> EmbedAsync(string text, CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await _httpClient.PostAsJsonAsync(
                $"{_baseUrl}/api/embeddings",
                new { model = _model, prompt = text },
                cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            var payload = await response.Content.ReadFromJsonAsync<OllamaEmbedResponse>(cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            var vec = payload?.Embedding ?? [];
            if (vec.Length > 0)
            {
                _dim = vec.Length;
                _failureNotified = false;
            }

            return vec;
        }
        catch (Exception)
        {
            await NotifyFailureOnceAsync(cancellationToken).ConfigureAwait(false);
            return HashEmbeddingFallback.Create(text, EmbeddingDim);
        }
    }

    public async Task<IReadOnlyList<float[]>> EmbedBatchAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken = default)
    {
        var results = new List<float[]>(texts.Count);
        foreach (var batch in texts.Chunk(8))
        {
            var tasks = batch.Select(t => EmbedAsync(t, cancellationToken)).ToArray();
            var batchResults = await Task.WhenAll(tasks).ConfigureAwait(false);
            results.AddRange(batchResults);
        }

        return results;
    }

    private async Task NotifyFailureOnceAsync(CancellationToken cancellationToken)
    {
        if (_failureNotified || _eventBus is null)
            return;
        _failureNotified = true;
        await _eventBus.PublishAsync(EventTopics.StatusChanged, new
        {
            status = "error",
            detail = $"Ollama embedding failed for model {_model}",
        }, cancellationToken).ConfigureAwait(false);
    }

    private sealed class OllamaEmbedResponse
    {
        public float[] Embedding { get; set; } = [];
    }
}

public sealed class MlxEmbedder : IEmbedder
{
    private readonly MlxEmbedderBridge _bridge;
    private readonly EventBus? _eventBus;
    private int? _dim;
    private bool _failureNotified;

    public MlxEmbedder(string modelName, int maxLength = 512, EventBus? eventBus = null, MlxEmbedderBridge? bridge = null)
    {
        _bridge = bridge ?? new MlxEmbedderBridge(modelName, maxLength);
        _eventBus = eventBus;
    }

    public int EmbeddingDim => _dim ?? 384;

    public async Task<float[]> EmbedAsync(string text, CancellationToken cancellationToken = default)
    {
        var batch = await EmbedBatchAsync([text], cancellationToken).ConfigureAwait(false);
        return batch.Count > 0 ? batch[0] : HashEmbeddingFallback.Create(text, EmbeddingDim);
    }

    public async Task<IReadOnlyList<float[]>> EmbedBatchAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken = default)
    {
        if (!MlxPlatform.IsSupported)
            return texts.Select(t => HashEmbeddingFallback.Create(t, EmbeddingDim)).ToList();

        try
        {
            var vectors = await _bridge.EmbedBatchAsync(texts, cancellationToken).ConfigureAwait(false);
            if (vectors.Count > 0 && vectors[0].Length > 0)
            {
                _dim = vectors[0].Length;
                _failureNotified = false;
            }

            return vectors.Select(v => v.ToArray()).ToList();
        }
        catch (Exception)
        {
            await NotifyFailureOnceAsync(cancellationToken).ConfigureAwait(false);
            return texts.Select(t => HashEmbeddingFallback.Create(t, EmbeddingDim)).ToList();
        }
    }

    private async Task NotifyFailureOnceAsync(CancellationToken cancellationToken)
    {
        if (_failureNotified || _eventBus is null)
            return;
        _failureNotified = true;
        await _eventBus.PublishAsync(EventTopics.StatusChanged, new
        {
            status = "error",
            detail = "MLX embedding failed",
        }, cancellationToken).ConfigureAwait(false);
    }
}

public static class EmbedderFactory
{
    public static IEmbedder Create(Settings settings, HttpClient httpClient, EventBus? eventBus = null)
    {
        var provider = (settings.RagEmbedProvider ?? "ollama").Trim().ToLowerInvariant();
        if (provider is "mlx" or "mlx_embeddings")
        {
            if (MlxPlatform.IsSupported)
                return new MlxEmbedder(settings.MlxEmbedModel, settings.MlxEmbedMaxLength, eventBus);
        }

        return new OllamaEmbedder(httpClient, settings.OllamaBaseUrl, settings.OllamaEmbedModel, eventBus);
    }
}
