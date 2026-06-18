using NAudio.Wave;

namespace Coach.Audio;

public static class AudioDeviceHelper
{
    public static int? FindInputDeviceIndex(string? partialName)
    {
        if (string.IsNullOrWhiteSpace(partialName))
            return null;

        if (OperatingSystem.IsMacOS() || OperatingSystem.IsLinux())
            return PortAudioDeviceHelper.FindInputDeviceIndex(partialName);

        try
        {
            for (var i = 0; i < WaveInEvent.DeviceCount; i++)
            {
                var caps = WaveInEvent.GetCapabilities(i);
                if (caps.ProductName.Contains(partialName, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
        }
        catch
        {
            return null;
        }

        return null;
    }

    public static int? ResolveSystemDeviceIndex(string? aggregateName, string? blackholeName)
    {
        if (!string.IsNullOrWhiteSpace(aggregateName))
        {
            var aggregate = FindInputDeviceIndex(aggregateName);
            if (aggregate is not null)
                return aggregate;
        }

        if (!string.IsNullOrWhiteSpace(blackholeName))
            return FindInputDeviceIndex(blackholeName);

        return null;
    }
}
