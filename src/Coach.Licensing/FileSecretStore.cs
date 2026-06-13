using System.Text.Json;

namespace Coach.Licensing;

public sealed class FileSecretStore : ISecretStore
{
    private readonly string _path;
    private readonly Dictionary<string, string> _cache;
    private readonly object _lock = new();

    public FileSecretStore(string appSupportDir)
    {
        _path = Path.Combine(appSupportDir, ".license_secrets.json");
        _cache = Load();
    }

    public string GetSecret(string key)
    {
        lock (_lock)
        {
            return _cache.TryGetValue(key, out var value) ? value : "";
        }
    }

    public void SetSecret(string key, string value)
    {
        lock (_lock)
        {
            if (string.IsNullOrEmpty(value))
            {
                _cache.Remove(key);
            }
            else
            {
                _cache[key] = value;
            }

            Persist();
        }
    }

    private Dictionary<string, string> Load()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return new Dictionary<string, string>(StringComparer.Ordinal);
            }

            return JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(_path))
                   ?? new Dictionary<string, string>(StringComparer.Ordinal);
        }
        catch
        {
            return new Dictionary<string, string>(StringComparer.Ordinal);
        }
    }

    private void Persist()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllText(_path, JsonSerializer.Serialize(_cache));
    }
}
