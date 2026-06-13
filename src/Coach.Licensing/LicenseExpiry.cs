namespace Coach.Licensing;

public static class LicenseExpiry
{
    public static bool IsExpiredAt(string? expiresAt)
    {
        if (string.IsNullOrWhiteSpace(expiresAt))
        {
            return false;
        }

        try
        {
            var normalized = expiresAt.Trim().Replace("Z", "+00:00", StringComparison.Ordinal);
            var expiry = DateTimeOffset.Parse(normalized, null, System.Globalization.DateTimeStyles.RoundtripKind);
            return DateTimeOffset.UtcNow > expiry.ToUniversalTime();
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
