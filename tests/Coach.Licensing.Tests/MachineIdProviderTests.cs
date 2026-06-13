using Coach.Licensing;

namespace Coach.Licensing.Tests;

public class MachineIdProviderTests
{
    [Fact]
    public void GetMachineId_ReturnsLowerHexSha256()
    {
        var provider = new MachineIdProvider(
            () => "serial:uuid",
            () => "hostname");

        var id = provider.GetMachineId();

        Assert.Equal(64, id.Length);
        Assert.Equal(id, id.ToLowerInvariant());
        Assert.Matches("^[0-9a-f]{64}$", id);
    }

    [Fact]
    public void GetMachineId_IsDeterministicForSameInput()
    {
        var provider = new MachineIdProvider(() => "serial:uuid", () => "hostname");
        Assert.Equal(provider.GetMachineId(), provider.GetMachineId());
    }

    [Fact]
    public void GetMachineId_ChangesWhenBaseChanges()
    {
        var first = new MachineIdProvider(() => "a", () => "a").GetMachineId();
        var second = new MachineIdProvider(() => "b", () => "b").GetMachineId();
        Assert.NotEqual(first, second);
    }
}
