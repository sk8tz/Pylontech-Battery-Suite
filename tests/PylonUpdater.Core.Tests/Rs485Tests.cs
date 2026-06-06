using PylonUpdater.Core.Emulation;
using PylonUpdater.Core.Protocol.Rs485;
using Xunit;

namespace PylonUpdater.Core.Tests;

public class Rs485Tests
{
    [Fact]
    public void Frame_Encode_HasSoiEoiAndValidChecksum()
    {
        byte[] frame = PylonFrame.Encode(2, 0x42, "FF");
        Assert.Equal(PylonFrame.Soi, frame[0]);
        Assert.Equal(PylonFrame.Eoi, frame[^1]);

        // Decoding our own frame must validate the checksum and round-trip the header.
        var f = PylonFrame.Decode(frame);
        Assert.Equal(0x46, f.Cid1);
        Assert.Equal(0x42, f.Cid2);
    }

    [Fact]
    public void InfoLength_MatchesSpecChecksumNibble()
    {
        // LENID 2 ("FF") → LCHKSUM nibble + 0x002 per the V2.8 length rule: ~(2)+1 nibble = 0xE.
        Assert.Equal(0xE002, PylonFrame.InfoLength(2));
        Assert.Equal(0, PylonFrame.InfoLength(0));
    }

    [Fact]
    public void Decode_RejectsCorruptedChecksum()
    {
        byte[] frame = PylonFrame.Encode(2, 0x42, "FF");
        frame[5] ^= 0x01; // corrupt a header hex char
        Assert.Throws<FormatException>(() => PylonFrame.Decode(frame));
    }

    [Fact]
    public void Analog_RoundTrip_ThroughEmulator()
    {
        var bat = new EmulatedPylonBattery(BatteryProfile.Up5000, 2);
        byte[] response = bat.HandleProtocol(0x42)!;
        var f = PylonFrame.Decode(response);
        var snap = BmsParsers.ParseAnalog(f.Info);

        Assert.Single(snap.Modules);
        var m = snap.Modules[0];
        Assert.Equal(15, m.CellVoltages.Length);
        Assert.InRange(m.Voltage, 40, 60);            // ~48 V pack
        Assert.Equal(42, m.CycleNumber);
        Assert.InRange(m.TotalCapacity, 99, 101);     // 100 Ah
        Assert.InRange(snap.StateOfCharge, 0.0, 1.0);
        Assert.True(m.CellDeltaMv is >= 0 and < 50);  // small simulated imbalance
    }

    [Fact]
    public void SystemParameters_RoundTrip()
    {
        var bat = new EmulatedPylonBattery(BatteryProfile.Up5000, 2);
        var f = PylonFrame.Decode(bat.HandleProtocol(0x47)!);
        var p = BmsParsers.ParseSystemParameters(f.Info);

        Assert.Equal(3.5, p.CellHighVoltageLimit, 3);
        Assert.Equal(2.8, p.CellLowVoltageLimit, 3);
        Assert.Equal(54.0, p.ModuleHighVoltageLimit, 1);
        Assert.Equal(100.0, p.ChargeCurrentLimit, 1);
        Assert.Equal(50.0, p.ChargeHighTemperatureLimit, 1);
    }

    [Fact]
    public void Management_RoundTrip_FlagsAndLimits()
    {
        var bat = new EmulatedPylonBattery(BatteryProfile.Up5000, 2);
        var f = PylonFrame.Decode(bat.HandleProtocol(0x92)!);
        var mgmt = BmsParsers.ParseManagement(f.Info);

        Assert.True(mgmt.ChargeEnable);
        Assert.True(mgmt.DischargeEnable);
        Assert.Equal(53.25, mgmt.ChargeVoltageLimit, 2);
        Assert.Equal(100.0, mgmt.ChargeCurrentLimit, 1);
    }

    [Fact]
    public void Manufacturer_RoundTrip()
    {
        var bat = new EmulatedPylonBattery(BatteryProfile.Up5000, 2);
        var f = PylonFrame.Decode(bat.HandleProtocol(0x51)!);
        var (dev, ver, man) = BmsParsers.ParseManufacturer(f.Info);
        Assert.Equal("UP5000", dev);
        Assert.Equal("2.1", ver);
        Assert.Contains("Pylon", man);
    }
}
