namespace Coach.App.Services;

internal static class PayloadHelper
{
    public static Dictionary<string, object?> AsDictionary(object? payload)
    {
        if (payload is Dictionary<string, object?> dict)
            return dict;

        if (payload is null)
            return new Dictionary<string, object?>();

        var result = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var property in payload.GetType().GetProperties())
            result[property.Name] = property.GetValue(payload);
        return result;
    }

    public static double ReadDouble(Dictionary<string, object?> payload, string key)
    {
        if (!payload.TryGetValue(key, out var value) || value is null)
            return 0;

        return value switch
        {
            double d => d,
            float f => f,
            int i => i,
            long l => l,
            decimal m => (double)m,
            _ => double.TryParse(value.ToString(), out var parsed) ? parsed : 0
        };
    }
}
