using Coach.Mlx;
using Coach.Mlx.Lm;

namespace Coach.Mlx.Tests;

public sealed class FakeMlxRunner : IMlxProcessRunner
{
    public string Response { get; set; } = "{\"text\":\"hello\"}";

    public Task<string> RunAsync(string script, string stdinJson, CancellationToken cancellationToken = default) =>
        Task.FromResult(Response);
}

public class MlxPlatformTests
{
    [Fact]
    public void EnsureSupported_ThrowsOnUnsupportedPlatform()
    {
        if (MlxPlatform.IsSupported)
            return;

        Assert.Throws<PlatformNotSupportedException>(() => MlxPlatform.EnsureSupported());
    }
}

public class MlxLmClientTests
{
    [Fact]
    public async Task GenerateAsync_ParsesSubprocessJson()
    {
        if (!MlxPlatform.IsSupported)
            return;

        var client = new MlxLmClient("model-path", runner: new FakeMlxRunner { Response = "{\"text\":\"generated\"}" });
        var text = await client.GenerateAsync("prompt");
        Assert.Equal("generated", text);
    }

    [Fact]
    public async Task HealthCheck_ReturnsFalseWithoutModelPath()
    {
        if (!MlxPlatform.IsSupported)
            return;

        var client = new MlxLmClient(string.Empty);
        Assert.False(await client.HealthCheckAsync());
    }
}

public class MlxEmbedderBridgeTests
{
    [Fact]
    public async Task EmbedBatchAsync_ParsesVectors()
    {
        if (!MlxPlatform.IsSupported)
            return;

        var bridge = new MlxEmbedderBridge("model", runner: new FakeMlxRunner
        {
            Response = "{\"vectors\":[[0.1,0.2],[0.3,0.4]]}",
        });
        var vectors = await bridge.EmbedBatchAsync(["a", "b"]);
        Assert.Equal(2, vectors.Count);
        Assert.Equal(2, vectors[0].Length);
    }
}

public class MlxSubprocessRunnerTests
{
    [Fact]
    public async Task RunAsync_ExecutesPythonAndReturnsStdout()
    {
        if (!MlxPlatform.IsSupported)
            return;

        var runner = new MlxSubprocessRunner();
        var output = await runner.RunAsync("import json; print(json.dumps({\"ok\": True}))", "{}");
        Assert.Contains("ok", output);
    }
}

public class MlxLmClientDefaultRunnerTests
{
    [Fact]
    public async Task DefaultClient_UsesInjectedRunnerWhenProvided()
    {
        if (!MlxPlatform.IsSupported)
            return;

        var client = new MlxLmClient("model", runner: new FakeMlxRunner { Response = "{\"text\":\"mlx\"}" });
        Assert.Equal("mlx", await client.GenerateAsync("hello"));
    }
}
