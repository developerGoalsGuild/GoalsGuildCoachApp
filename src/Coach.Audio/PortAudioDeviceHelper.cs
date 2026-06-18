using PortAudioSharp;

namespace Coach.Audio;

internal static class PortAudioDeviceHelper
{
    public static int? FindInputDeviceIndex(string partialName)
    {
        if (string.IsNullOrWhiteSpace(partialName))
            return null;

        PortAudioRuntime.EnsureInitialized();
        try
        {
            for (var i = 0; i < PortAudio.DeviceCount; i++)
            {
                var info = PortAudio.GetDeviceInfo(i);
                if (info.maxInputChannels > 0 &&
                    info.name.Contains(partialName, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }
        }
        catch
        {
            return null;
        }
        finally
        {
            PortAudioRuntime.Release();
        }

        return null;
    }

    public static int? ResolveDefaultInputDevice()
    {
        PortAudioRuntime.EnsureInitialized();
        try
        {
            var device = PortAudio.DefaultInputDevice;
            if (device == PortAudio.NoDevice)
                return null;

            var info = PortAudio.GetDeviceInfo(device);
            return info.maxInputChannels > 0 ? device : null;
        }
        catch
        {
            return null;
        }
        finally
        {
            PortAudioRuntime.Release();
        }
    }
}
