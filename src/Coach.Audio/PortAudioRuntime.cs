using PortAudioSharp;

namespace Coach.Audio;

internal static class PortAudioRuntime
{
    private static int _refCount;
    private static readonly object Lock = new();

    public static void EnsureInitialized()
    {
        lock (Lock)
        {
            if (_refCount++ == 0)
                PortAudio.Initialize();
        }
    }

    public static void Release()
    {
        lock (Lock)
        {
            if (_refCount <= 0)
                return;

            if (--_refCount == 0)
            {
                try
                {
                    PortAudio.Terminate();
                }
                catch
                {
                    // Ignore shutdown races when multiple streams stop together.
                }
            }
        }
    }
}
