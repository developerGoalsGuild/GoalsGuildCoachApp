namespace Coach.Licensing;

public sealed class InMemorySecretStore : ISecretStore
{
    private readonly Dictionary<string, string> _secrets = new(StringComparer.Ordinal);

    public string GetSecret(string key) =>
        _secrets.TryGetValue(key, out var value) ? value : "";

    public void SetSecret(string key, string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            _secrets.Remove(key);
            return;
        }

        _secrets[key] = value;
    }
}
