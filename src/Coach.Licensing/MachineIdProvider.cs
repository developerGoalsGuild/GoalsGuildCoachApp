using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

namespace Coach.Licensing;

public interface IMachineIdProvider
{
    string GetMachineId();
}

public sealed class MachineIdProvider : IMachineIdProvider
{
    private readonly Func<string>? _darwinBaseProvider;
    private readonly Func<string>? _otherBaseProvider;
    private static Func<string>? _defaultDarwinBaseOverride;

    internal static void SetDefaultDarwinBaseOverrideForTests(Func<string>? provider) =>
        _defaultDarwinBaseOverride = provider;

    public MachineIdProvider()
    {
    }

    internal MachineIdProvider(Func<string> darwinBaseProvider, Func<string> otherBaseProvider)
    {
        _darwinBaseProvider = darwinBaseProvider;
        _otherBaseProvider = otherBaseProvider;
    }

    public string GetMachineId()
    {
        string baseValue;
        if (OperatingSystem.IsMacOS())
        {
            baseValue = _darwinBaseProvider?.Invoke()
                        ?? _defaultDarwinBaseOverride?.Invoke()
                        ?? GetDarwinBase();
        }
        else
        {
            baseValue = _otherBaseProvider?.Invoke() ?? Environment.MachineName;
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(baseValue))).ToLowerInvariant();
    }

    private static string GetDarwinBase()
    {
        var serial = IoRegValue("IOPlatformSerialNumber");
        var uuid = IoRegValue("IOPlatformUUID");
        return $"{serial}:{uuid}";
    }

    private static string IoRegValue(string key)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = "ioreg",
                Arguments = "-rd1 -c IOPlatformExpertDevice",
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            });

            if (process is null)
            {
                return "";
            }

            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();

            var marker = $"\"{key}\" = \"";
            foreach (var line in output.Split('\n'))
            {
                var idx = line.IndexOf(marker, StringComparison.Ordinal);
                if (idx < 0)
                {
                    continue;
                }

                var start = idx + marker.Length;
                var end = line.IndexOf('"', start);
                if (end > start)
                {
                    return line[start..end].Trim();
                }
            }
        }
        catch
        {
            // Fall back to empty values when ioreg is unavailable.
        }

        return "";
    }
}
