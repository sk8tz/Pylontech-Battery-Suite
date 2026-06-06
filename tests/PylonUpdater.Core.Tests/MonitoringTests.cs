using PylonUpdater.Core.Monitoring;
using Xunit;

namespace PylonUpdater.Core.Tests;

public class MonitoringTests
{
    // Column offsets matching PwrParser / the original firmware.
    private const int Voltage = 6, Current = 13, Tempr = 20, CTL = 27, CTH = 34, CVL = 41, CVH = 48;
    private const int Base = 55, VSt = 64, CSt = 73, TSt = 82, Soc = 91, Time = 100, BVSt = 121, BTSt = 130;

    /// <summary>Builds a fixed-width pwr data row with each field at its exact column offset.</summary>
    private static string Row(int index, params (int Pos, string Val)[] fields)
    {
        var buf = new char[140];
        Array.Fill(buf, ' ');
        void Put(int pos, string v)
        {
            for (int i = 0; i < v.Length && pos + i < buf.Length; i++) buf[pos + i] = v[i];
        }
        Put(0, index.ToString());
        foreach (var (pos, val) in fields) Put(pos, val);
        return new string(buf).TrimEnd();
    }

    private static string PresentRow(int index, string baseState, long voltage, long current,
        long tempr, long ctl, long cth, long cvl, long cvh, int soc, string state = "Normal") =>
        Row(index,
            (Voltage, voltage.ToString()), (Current, current.ToString()), (Tempr, tempr.ToString()),
            (CTL, ctl.ToString()), (CTH, cth.ToString()), (CVL, cvl.ToString()), (CVH, cvh.ToString()),
            (Base, baseState), (VSt, state), (CSt, state), (TSt, state),
            (Soc, soc + "%"), (Time, "2019-06-08 04:00:30"), (BVSt, state), (BTSt, state));

    private static string Wrap(params string[] rows) =>
        "@\r\r\nPower Volt ...\r\r\n" + string.Join("\r\r\n", rows) +
        "\r\r\nCommand completed successfully\r\n$$\r\n\rpylon>";

    [Fact]
    public void Parse_SinglePack_ExtractsAllFieldsAtCorrectOffsets()
    {
        string response = Wrap(PresentRow(1, "Dischg", 49735, -1440, 22000, 19000, 19000, 3315, 3317, 93));

        Assert.True(PwrParser.TryParse(response, out var stack));
        Assert.Equal(1, stack.BatteryCount);
        var b = stack.Batteries[0];
        Assert.True(b.IsPresent);
        Assert.Equal(49735, b.Voltage);
        Assert.Equal(-1440, b.Current);
        Assert.Equal(22000, b.Tempr);
        Assert.Equal(19000, b.CellTempLow);
        Assert.Equal(3315, b.CellVoltLow);
        Assert.Equal(3317, b.CellVoltHigh);
        Assert.Equal(93, b.Soc);
        Assert.Equal("Dischg", b.BaseState);
        Assert.True(b.IsDischarging);
        Assert.True(b.IsNormal);
    }

    [Fact]
    public void Parse_StackAggregation_Discharging()
    {
        string response = Wrap(
            PresentRow(1, "Dischg", 49735, -1440, 22000, 19000, 19000, 3315, 3317, 93),
            PresentRow(2, "Dischg", 49600, -1500, 22000, 19000, 19000, 3310, 3320, 90));

        Assert.True(PwrParser.TryParse(response, out var stack));
        Assert.Equal(2, stack.BatteryCount);
        Assert.Equal("Dischg", stack.BaseState);
        Assert.Equal(90, stack.Soc);                 // lowest SOC when not all charging
        Assert.Equal(-2940, stack.CurrentDC);        // sum of currents
        Assert.Equal((49735 + 49600) / 2, stack.AvgVoltage);
        Assert.True(stack.PowerDC < 0);              // discharging
        Assert.True(stack.EstPowerAc < 0);
        Assert.True(stack.IsNormal);
    }

    [Fact]
    public void Parse_AllCharging_UsesAverageSoc_AndChargeState()
    {
        string response = Wrap(
            PresentRow(1, "Charge", 50000, 1000, 22000, 19000, 19000, 3340, 3345, 80),
            PresentRow(2, "Charge", 50000, 1200, 22000, 19000, 19000, 3340, 3345, 90));

        Assert.True(PwrParser.TryParse(response, out var stack));
        Assert.Equal("Charge", stack.BaseState);
        Assert.Equal(85, stack.Soc);                 // average SOC while charging
        Assert.True(stack.PowerDC > 0);
        Assert.True(stack.EstPowerAc > stack.PowerDC); // charging losses add on AC side
    }

    [Fact]
    public void Parse_AbsentPack_IsNotPresent_AndStopsCount()
    {
        string response = Wrap(
            PresentRow(1, "Idle", 49000, 0, 16000, 16000, 16000, 3300, 3300, 50),
            Row(2, (Base, "Absent")));

        Assert.True(PwrParser.TryParse(response, out var stack));
        Assert.Equal(1, stack.BatteryCount);
        Assert.Equal("Idle", stack.BaseState);
        Assert.False(stack.Batteries[1].IsPresent);
    }

    [Fact]
    public void Parse_WithoutSuccessMarker_Fails()
    {
        Assert.False(PwrParser.TryParse("garbage without marker", out _));
    }

    [Fact]
    public void Stack_Json_HasOriginalShape()
    {
        string response = Wrap(PresentRow(1, "Dischg", 49735, -1440, 22000, 19000, 19000, 3315, 3317, 93));
        Assert.True(PwrParser.TryParse(response, out var stack));

        string json = stack.ToJson();
        Assert.Contains("\"soc\":", json);
        Assert.Contains("\"estPowerAC\":", json);
        Assert.Contains("\"baseState\":\"Dischg\"", json);
        Assert.Contains("\"isNormal\":true", json);
    }

    [Theory]
    [InlineData(-2000, 0.94)]
    [InlineData(-800, 0.90)]
    [InlineData(-300, 0.87)]
    [InlineData(2000, 1.06)]
    [InlineData(800, 1.10)]
    [InlineData(300, 1.13)]
    public void EstPowerAc_AppliesSofarLossModel(long powerDc, double factor)
    {
        // Construct a stack whose PowerDC equals powerDc by setting current/voltage.
        var stack = new BatteryStack { CurrentDC = powerDc * 1000, AvgVoltage = 1000 };
        Assert.Equal((long)(powerDc * factor), stack.EstPowerAc);
    }
}
