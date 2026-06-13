namespace Coach.Licensing;

public interface ISecretStore
{
    string GetSecret(string key);

    void SetSecret(string key, string value);
}
