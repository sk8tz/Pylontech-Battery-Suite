using PylonUpdater.Core.Monitoring;
using Xunit;

namespace PylonUpdater.Core.Tests;

/// <summary>
/// Parser tests against a real UP5000-family console capture (firmware 2025-03), to lock in
/// compatibility with the single-space-delimited, extra-column ("LC.St") output of real hardware.
/// Source: ned-kelly Pylontech console gist.
/// </summary>
public class RealCaptureTests
{
    private const string RealPwr =
        "pwr\r\r\n@\r\r\n" +
        "Power Volt Curr Tempr Tlow Thigh Vlow Vhigh Base.St Volt.St Curr.St Temp.St Coulomb LC. St Time B.V.St B.T.St\r\r\n" +
        "1 51688 0 36000 36000 36000 3347 3495 Charge OV Normal Normal 52% OFF 2025-03-09 19:11:40 Normal Normal\r\r\n" +
        "2 55084 -15 35000 35000 35000 3357 3974 Dischg Normal Normal Normal 29% OFF 2025-03-09 18:45:30 Normal Normal\r\r\n" +
        "Command completed successfully\r\n$$\r\n\rpylon>";

    [Fact]
    public void Pwr_RealUp5000_ParsesDespiteSingleSpacingAndExtraColumn()
    {
        Assert.True(PwrParser.TryParse(RealPwr, out var stack));
        Assert.Equal(2, stack.BatteryCount);

        var b1 = stack.Batteries[0];
        Assert.Equal(51688, b1.Voltage);       // 51.688 V
        Assert.Equal(0, b1.Current);
        Assert.Equal(36000, b1.Tempr);
        Assert.Equal(3347, b1.CellVoltLow);
        Assert.Equal(3495, b1.CellVoltHigh);
        Assert.Equal("Charge", b1.BaseState);
        Assert.Equal("OV", b1.VoltageState);   // over-voltage → not normal
        Assert.Equal(52, b1.Soc);
        Assert.Equal("Normal", b1.BVSt);        // read from end, past the extra LC.St column
        Assert.Equal("Normal", b1.BTSt);
        Assert.False(b1.IsNormal);              // OV flagged

        var b2 = stack.Batteries[1];
        Assert.Equal(-15, b2.Current);
        Assert.Equal(29, b2.Soc);
        Assert.True(b2.IsDischarging);

        Assert.Equal("Alarm!", stack.BaseState); // pack 1 OV
    }

    private const string RealBat =
        "bat\r\r\n" +
        "Battery Volt Curr Tempr Base State Volt. State Curr. State Temp. State Coulomb\r\r\n" +
        "0 3423 0 36000 Charge Normal Normal Normal 60% 30056 mAH\r\r\n" +
        "1 3453 0 36000 Charge Normal Normal Normal 60% 30385 mAH\r\r\n" +
        "Command completed successfully\r\n$$\r\n\rpylon>";

    [Fact]
    public void Bat_RealUp5000_ParsesCellsWithCapacity()
    {
        Assert.True(BatParser.TryParse(RealBat, 1, out var pack));
        Assert.Equal(2, pack.Cells.Count);
        Assert.Equal(3423, pack.Cells[0].Voltage);
        Assert.Equal(36000, pack.Cells[0].Temperature);
        Assert.Equal("Charge", pack.Cells[0].BaseState);
        Assert.Equal(60, pack.Cells[0].SocPercent);
        Assert.Equal(30056, pack.Cells[0].Capacity);
        Assert.Equal(30, pack.VoltageDeltaMv);   // 3453 − 3423
    }
}
