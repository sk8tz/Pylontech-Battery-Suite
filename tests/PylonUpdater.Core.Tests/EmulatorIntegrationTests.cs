using PylonUpdater.Core.Config;
using PylonUpdater.Core.Emulation;
using PylonUpdater.Core.Services;
using Xunit;

namespace PylonUpdater.Core.Tests;

/// <summary>
/// End-to-end: the console emulator + ConnectionService handshake + BatteryMonitor parsing,
/// proving the app can run a full monitoring session (incl. time-series polls) with no hardware.
/// </summary>
public class EmulatorIntegrationTests
{
    [Fact]
    public async Task ConsoleEmulator_Connect_Poll_Cells_Soh()
    {
        var transport = new EmulatedSerialTransport(BatteryProfile.Up5000);
        var conn = new ConnectionService(PylonConfig.Default());

        bool ok = await conn.ConnectAsync(transport, 115200, immediate: false, resumeLast: false, LinkMode.Console);
        Assert.True(ok);
        Assert.Equal("UP5000", conn.Device?.DeviceName);
        Assert.Equal("NF4.E2", conn.Device?.Board);

        var monitor = new BatteryMonitor(conn);

        var stack = await monitor.PollOnceAsync();
        Assert.NotNull(stack);
        Assert.Equal(1, stack!.BatteryCount);
        Assert.InRange(stack.Soc, 0, 100);

        var cells = await monitor.FetchCellsAsync(1);
        Assert.NotNull(cells);
        Assert.Equal(15, cells!.Cells.Count);
        Assert.True(cells.VoltageDeltaMv is >= 0 and < 50);

        var health = await monitor.FetchHealthAsync();
        Assert.Equal(15, health.Count);
        Assert.All(health, h => Assert.True(h.IsNormal));

        await conn.DisconnectAsync();
    }

    [Fact]
    public async Task ProtocolEmulator_Connect_ReadsAnalog()
    {
        var transport = new EmulatedSerialTransport(BatteryProfile.Us3000c);
        var conn = new ConnectionService(PylonConfig.Default());

        bool ok = await conn.ConnectAsync(transport, 115200, immediate: false, resumeLast: false, LinkMode.Protocol);
        Assert.True(ok);
        Assert.NotNull(conn.Protocol);

        var snap = await conn.Protocol!.GetAnalogAsync();
        Assert.Single(snap.Modules);
        Assert.InRange(snap.StateOfCharge, 0.0, 1.0);
        Assert.InRange(snap.Modules[0].TotalCapacity, 73, 75); // US3000C ≈ 74 Ah

        await conn.DisconnectAsync();
    }
}
