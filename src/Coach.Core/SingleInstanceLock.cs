namespace Coach.Core;

public sealed class SingleInstanceLock : IDisposable
{
    private static SingleInstanceLock? _held;
    private readonly FileStream _handle;
    private readonly string _lockPath;
    private bool _disposed;

    private SingleInstanceLock(FileStream handle, string lockPath)
    {
        _handle = handle;
        _lockPath = lockPath;
        _held = this;
    }

    public static bool TryAcquire(string appSupportDir, out SingleInstanceLock? instanceLock)
    {
        instanceLock = null;
        if (_held is not null)
        {
            instanceLock = _held;
            return true;
        }

        Directory.CreateDirectory(appSupportDir);
        var lockPath = Path.Combine(appSupportDir, Config.AppConstants.LockFileName);

        try
        {
            var handle = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            if (OperatingSystem.IsWindows())
                handle.Lock(0, 1);
            else
                UnixFileLock.TryLock(handle);
            handle.SetLength(0);
            using var writer = new StreamWriter(handle, leaveOpen: true) { AutoFlush = true };
            writer.Write(Environment.ProcessId);
            handle.Flush();

            instanceLock = new SingleInstanceLock(handle, lockPath);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        try
        {
            if (OperatingSystem.IsWindows())
                _handle.Unlock(0, 1);
            else
                UnixFileLock.Unlock(_handle);
        }
        catch (IOException)
        {
        }

        _handle.Dispose();
        _held = null;
        _disposed = true;
        GC.SuppressFinalize(this);
    }

    private static class UnixFileLock
    {
        public static void TryLock(FileStream stream)
        {
            if (Interop.flock(stream.SafeFileHandle.DangerousGetHandle(), Interop.LOCK_EX | Interop.LOCK_NB) != 0)
                throw new IOException("Could not acquire file lock.");
        }

        public static void Unlock(FileStream stream)
        {
            Interop.flock(stream.SafeFileHandle.DangerousGetHandle(), Interop.LOCK_UN);
        }

        private static class Interop
        {
            internal const int LOCK_EX = 0x2;
            internal const int LOCK_NB = 0x4;
            internal const int LOCK_UN = 0x8;

            [System.Runtime.InteropServices.DllImport("libc", SetLastError = true)]
            internal static extern int flock(IntPtr fd, int operation);
        }
    }
}
