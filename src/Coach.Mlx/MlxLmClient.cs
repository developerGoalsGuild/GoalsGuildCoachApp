using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Coach.Mlx;

namespace Coach.Mlx.Lm;

public interface IMlxProcessRunner
{
    Task<string> RunAsync(string script, string stdinJson, CancellationToken cancellationToken = default);
}

public sealed class MlxSubprocessRunner : IMlxProcessRunner
{
    public async Task<string> RunAsync(string script, string stdinJson, CancellationToken cancellationToken = default)
    {
        MlxPlatform.EnsureSupported();

        var psi = new ProcessStartInfo
        {
            FileName = "python3",
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        psi.ArgumentList.Add("-c");
        psi.ArgumentList.Add(script);

        using var process = Process.Start(psi)
            ?? throw new InvalidOperationException("Failed to start python3 for MLX bridge.");

        await process.StandardInput.WriteAsync(stdinJson.AsMemory(), cancellationToken).ConfigureAwait(false);
        process.StandardInput.Close();

        var stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);

        var stdout = await stdoutTask.ConfigureAwait(false);
        var stderr = await stderrTask.ConfigureAwait(false);
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"MLX subprocess failed ({process.ExitCode}): {stderr}");

        return stdout;
    }
}

public sealed class MlxLmClient : IAsyncDisposable
{
    private readonly string _modelPath;
    private readonly int _maxTokens;
    private readonly IMlxProcessRunner _runner;

    public MlxLmClient(string modelPath, int maxTokens = 4096, IMlxProcessRunner? runner = null)
    {
        _modelPath = (modelPath ?? string.Empty).Trim();
        _maxTokens = Math.Clamp(maxTokens, 256, 131_072);
        _runner = runner ?? new MlxSubprocessRunner();
    }

    public async Task<string> GenerateAsync(
        string prompt,
        string system = "",
        double temperature = 0.3,
        CancellationToken cancellationToken = default)
    {
        MlxPlatform.EnsureSupported();
        if (string.IsNullOrWhiteSpace(_modelPath))
            throw new InvalidOperationException("No MLX-LM model path configured.");

        var payload = JsonSerializer.Serialize(new
        {
            action = "generate",
            model_path = _modelPath,
            prompt,
            system,
            temperature,
            max_tokens = _maxTokens,
        });

        var script = """
from mlx_lm import load, generate
from mlx_lm.sample_utils import make_sampler
import json, sys
req = json.load(sys.stdin)
model, tok = load(req['model_path'])
messages = []
if req.get('system'):
    messages.append({'role':'system','content':req['system']})
messages.append({'role':'user','content':req['prompt']})
if getattr(tok, 'chat_template', None):
    formatted = tok.apply_chat_template(messages, tokenize=False, add_generation_prompt=True)
else:
    formatted = req['prompt'] if not req.get('system') else f"System:\\n{req['system']}\\n\\nUser:\\n{req['prompt']}"
sampler = make_sampler(temp=float(req.get('temperature', 0.3)), top_p=0.95)
text = generate(model, tok, prompt=formatted, max_tokens=int(req.get('max_tokens', 4096)), sampler=sampler, verbose=False)
print(json.dumps({'text': str(text).strip()}))
""";

        var stdout = await _runner.RunAsync(script, payload, cancellationToken).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(stdout);
        return doc.RootElement.GetProperty("text").GetString() ?? string.Empty;
    }

    public Task<bool> HealthCheckAsync(CancellationToken cancellationToken = default)
    {
        if (!MlxPlatform.IsSupported)
            return Task.FromResult(false);
        return Task.FromResult(!string.IsNullOrWhiteSpace(_modelPath));
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

public sealed class MlxEmbedderBridge
{
    private readonly string _modelName;
    private readonly int _maxLength;
    private readonly IMlxProcessRunner _runner;

    public MlxEmbedderBridge(string modelName, int maxLength = 512, IMlxProcessRunner? runner = null)
    {
        _modelName = (modelName ?? string.Empty).Trim();
        _maxLength = Math.Clamp(maxLength, 64, 2048);
        _runner = runner ?? new MlxSubprocessRunner();
    }

    public async Task<IReadOnlyList<float[]>> EmbedBatchAsync(
        IReadOnlyList<string> texts,
        CancellationToken cancellationToken = default)
    {
        MlxPlatform.EnsureSupported();
        if (texts.Count == 0)
            return [];

        var payload = JsonSerializer.Serialize(new
        {
            action = "embed",
            model_name = _modelName,
            texts,
            max_length = _maxLength,
        });

        var script = """
from mlx_embeddings import load, generate
import mlx.core as mx
import json, sys, numpy as np
req = json.load(sys.stdin)
model, tok = load(req['model_name'])
out = generate(model, tok, texts=req['texts'], max_length=int(req.get('max_length', 512)), padding=True, truncation=True)
emb = out.text_embeds
mx.eval(emb)
arr = np.asarray(emb, dtype=np.float64)
if arr.ndim == 1:
    vectors = [arr.astype(float).tolist()]
else:
    vectors = arr.astype(float).tolist()
print(json.dumps({'vectors': vectors}))
""";

        var stdout = await _runner.RunAsync(script, payload, cancellationToken).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(stdout);
        var list = new List<float[]>();
        foreach (var item in doc.RootElement.GetProperty("vectors").EnumerateArray())
        {
            var vec = item.EnumerateArray().Select(e => (float)e.GetDouble()).ToArray();
            list.Add(vec);
        }

        return list;
    }
}
