using Coach.Core.Config;

namespace Coach.App.DeepLink;

public sealed class DeepLinkHandler
{
    public const string ActivationScheme = "goalscoach";
    private const string RelayFilename = "pending_activation.json";

    private readonly string _dataDir;
    private readonly Action<Dictionary<string, string>>? _onActivation;
    private Dictionary<string, string> _pending = new();
    private Timer? _relayTimer;

    public DeepLinkHandler(Settings settings, Action<Dictionary<string, string>>? onActivation = null)
    {
        _dataDir = settings.DataDir;
        _onActivation = onActivation;
    }

    public void Install()
    {
        UrlProtocolRegistrar.Register();
        _relayTimer = new Timer(_ => PollRelay(), null, TimeSpan.Zero, TimeSpan.FromMilliseconds(750));
    }

    public void ParseArgvActivation(IEnumerable<string>? args = null)
    {
        foreach (var arg in args ?? Environment.GetCommandLineArgs())
        {
            var payload = ParseActivationUrl(arg);
            if (payload is not null)
            {
                SetPendingActivation(payload);
                return;
            }
        }
    }

    public static Dictionary<string, string>? ParseActivationUrl(string url)
    {
        var raw = (url ?? "").Trim().Trim('"').Trim('\'');
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        if (!Uri.TryCreate(raw, UriKind.Absolute, out var uri))
            return null;

        var scheme = uri.Scheme.ToLowerInvariant().Replace("-", "");
        if (scheme != ActivationScheme)
            return null;

        var host = uri.Host.ToLowerInvariant();
        var path = uri.AbsolutePath.Trim('/').ToLowerInvariant();
        if (host is not "" and not "activate" && path != "activate")
            return null;

        var query = ParseQuery(uri.Query);
        var email = query.GetValueOrDefault("email")?.Trim() ?? "";
        var token = query.GetValueOrDefault("token")?.Trim() ?? "";
        var licenseKey = query.GetValueOrDefault("key")?.Trim()
            ?? query.GetValueOrDefault("license_key")?.Trim() ?? "";

        if (string.IsNullOrEmpty(email) && string.IsNullOrEmpty(token) && string.IsNullOrEmpty(licenseKey))
            return null;

        var payload = new Dictionary<string, string>();
        if (!string.IsNullOrEmpty(email))
            payload["email"] = email;
        if (!string.IsNullOrEmpty(token))
            payload["token"] = token;
        if (!string.IsNullOrEmpty(licenseKey))
            payload["license_key"] = licenseKey;
        return payload;
    }

    public void SetPendingActivation(Dictionary<string, string> payload)
    {
        if (payload.Count == 0)
            return;

        _pending = new Dictionary<string, string>(payload);
        _onActivation?.Invoke(new Dictionary<string, string>(_pending));
    }

    public Dictionary<string, string> ConsumePendingActivation()
    {
        var copy = new Dictionary<string, string>(_pending);
        _pending.Clear();
        return copy;
    }

    public Dictionary<string, string> GetPendingActivation() => new(_pending);

    public void WriteActivationRelay(Dictionary<string, string> payload)
    {
        Directory.CreateDirectory(_dataDir);
        var path = Path.Combine(_dataDir, RelayFilename);
        File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(payload));
    }

    public Dictionary<string, string>? ConsumeActivationRelay()
    {
        var path = Path.Combine(_dataDir, RelayFilename);
        if (!File.Exists(path))
            return null;

        try
        {
            var raw = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path));
            File.Delete(path);
            return raw;
        }
        catch
        {
            try
            {
                File.Delete(path);
            }
            catch
            {
            }

            return null;
        }
    }

    private void PollRelay()
    {
        var payload = ConsumeActivationRelay();
        if (payload is not null)
            SetPendingActivation(payload);
    }

    public void Dispose() => _relayTimer?.Dispose();

    private static Dictionary<string, string> ParseQuery(string query)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(query))
            return result;

        var trimmed = query.TrimStart('?');
        foreach (var part in trimmed.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var pieces = part.Split('=', 2);
            var key = Uri.UnescapeDataString(pieces[0]);
            var value = pieces.Length > 1 ? Uri.UnescapeDataString(pieces[1]) : "";
            result[key] = value;
        }

        return result;
    }
}
