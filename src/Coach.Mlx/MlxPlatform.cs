using System.Runtime.InteropServices;

namespace Coach.Mlx;

public static class MlxPlatform
{
    public static bool IsSupported =>
        OperatingSystem.IsMacOS() &&
        RuntimeInformation.ProcessArchitecture == Architecture.Arm64;

    public static void EnsureSupported()
    {
        if (!IsSupported)
            throw new PlatformNotSupportedException("MLX is only available on macOS arm64.");
    }
}
