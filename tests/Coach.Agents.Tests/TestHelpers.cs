using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coach.Agents.Llm;
using Coach.Core.Config;
using Coach.Licensing;

namespace Coach.Agents.Tests;

internal static class TestEnvironment
{
    public static void EnableDevMode()
    {
        Environment.SetEnvironmentVariable("GOALSGUILD_DEV_MODE", "1");
        LicenseGuard.SetDevBypassOverrideForTests(_ => true);
    }

    public static string CreateTempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"coach-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }
}

internal sealed class StubHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        Task.FromResult(responder(request));
}

internal static class LlmTestResponses
{
    public static HttpResponseMessage OkJson(object payload) =>
        new(HttpStatusCode.OK) { Content = JsonContent.Create(payload) };

    public static HttpResponseMessage OkString(string json) =>
        new(HttpStatusCode.OK) { Content = new StringContent(json) };
}

internal sealed class FakeEmbedder : Coach.Rag.Embedding.IEmbedder
{
    public int EmbeddingDim => 8;

    public Task<float[]> EmbedAsync(string text, CancellationToken cancellationToken = default) =>
        Task.FromResult(Coach.Rag.Storage.HashEmbeddingFallback.Create(text, EmbeddingDim));

    public Task<IReadOnlyList<float[]>> EmbedBatchAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<float[]>>(texts.Select(t => Coach.Rag.Storage.HashEmbeddingFallback.Create(t, EmbeddingDim)).ToList());
}
