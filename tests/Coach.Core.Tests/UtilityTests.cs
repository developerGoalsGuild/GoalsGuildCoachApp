using Coach.Core;
using Coach.Core.Utils;
using FluentAssertions;
using Microsoft.Extensions.Logging;

namespace Coach.Core.Tests;

public class UtilityTests
{
    [Fact]
    public void LoggingFactory_CreatesLoggerAndWritesFile()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        using var factory = LoggingFactory.CreateLoggerFactory(temp, LogLevel.Information);
        var logger = factory.CreateLogger("Coach.Core.Test");
        logger.LogInformation("hello from test");

        var logFile = Path.Combine(temp, Coach.Core.Config.AppConstants.LogFileName);
        File.Exists(logFile).Should().BeTrue();
        File.ReadAllText(logFile).Should().Contain("hello from test");
    }

    [Fact]
    public void SingleInstanceLock_FirstAcquireSucceeds()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        SingleInstanceLock.TryAcquire(temp, out var first).Should().BeTrue();
        first.Should().NotBeNull();
        first!.Dispose();
    }

    [Fact]
    public void SingleInstanceLock_SecondAcquireInSameProcessReturnsHeldLock()
    {
        var temp = TestEnvironment.CreateTempDirectory();
        SingleInstanceLock.TryAcquire(temp, out var first).Should().BeTrue();
        SingleInstanceLock.TryAcquire(temp, out var second).Should().BeTrue();
        ReferenceEquals(first, second).Should().BeTrue();
        first!.Dispose();
    }

    [Fact]
    public void SingleInstanceLock_ContentionReturnsFalse()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var temp = TestEnvironment.CreateTempDirectory();
        var lockPath = Path.Combine(temp, Coach.Core.Config.AppConstants.LockFileName);
        using var blocker = new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        blocker.Lock(0, 1);

        SingleInstanceLock.TryAcquire(temp, out var instanceLock).Should().BeFalse();
        instanceLock.Should().BeNull();
    }
}
