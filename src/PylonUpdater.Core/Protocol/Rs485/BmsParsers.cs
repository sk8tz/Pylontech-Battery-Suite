using System.Text;

namespace PylonUpdater.Core.Protocol.Rs485;

/// <summary>
/// Decoders for the V2.8 INFO payloads. Field order, sizes and scaling are a faithful port of
/// python-pylontech's construct definitions. The leading INFO byte is the command/info flag and is
/// skipped (callers pass the full INFO; parsers start at offset 1) — matching <c>f.info[1:]</c>.
/// </summary>
public static class BmsParsers
{
    /// <summary>Analog values (CID2 0x42, broadcast "FF") for all modules.</summary>
    public static AnalogSnapshot ParseAnalog(byte[] info)
    {
        var r = new PayloadReader(info, 1); // skip info flag
        int modules = r.U8();
        var list = new List<ModuleAnalog>(modules);
        for (int m = 0; m < modules; m++)
            list.Add(ReadModule(r, m + 1));
        return new AnalogSnapshot { Modules = list };
    }

    /// <summary>Analog values for a single module (CID2 0x42 with a device id). Starts with module number.</summary>
    public static ModuleAnalog ParseAnalogSingle(byte[] info)
    {
        var r = new PayloadReader(info, 1);
        int moduleNo = r.U8();
        return ReadModule(r, moduleNo);
    }

    private static ModuleAnalog ReadModule(PayloadReader r, int index)
    {
        int cells = r.U8();
        var cellV = new double[cells];
        for (int i = 0; i < cells; i++) cellV[i] = r.VoltSigned();

        int temps = r.U8();
        double avgBms = r.Celsius();
        var temperatures = new double[Math.Max(0, temps - 1)];
        for (int i = 0; i < temperatures.Length; i++) temperatures[i] = r.Celsius();

        double current = r.Amp();
        double voltage = r.Volt();
        double remaining1 = r.Kilo();
        int udi = r.U8();
        double total1 = r.Kilo();
        int cycles = r.U16();

        double remaining = remaining1, total = total1;
        if (udi > 2)
        {
            remaining = r.Kilo24();
            total = r.Kilo24();
        }

        return new ModuleAnalog
        {
            Index = index,
            CellVoltages = cellV,
            AverageBmsTemperature = avgBms,
            Temperatures = temperatures,
            Current = current,
            Voltage = voltage,
            RemainingCapacity = remaining,
            TotalCapacity = total,
            CycleNumber = cycles
        };
    }

    /// <summary>System limit parameters (CID2 0x47).</summary>
    public static SystemParameters ParseSystemParameters(byte[] info)
    {
        var r = new PayloadReader(info, 1);
        return new SystemParameters
        {
            CellHighVoltageLimit = r.Volt(),
            CellLowVoltageLimit = r.Volt(),
            CellUnderVoltageLimit = r.VoltSigned(),
            ChargeHighTemperatureLimit = r.Celsius(),
            ChargeLowTemperatureLimit = r.Celsius(),
            ChargeCurrentLimit = r.Amp(),
            ModuleHighVoltageLimit = r.Volt(),
            ModuleLowVoltageLimit = r.Volt(),
            ModuleUnderVoltageLimit = r.Volt(),
            DischargeHighTemperatureLimit = r.Celsius(),
            DischargeLowTemperatureLimit = r.Celsius(),
            DischargeCurrentLimit = r.Amp()
        };
    }

    /// <summary>Charge/discharge management info + status flags (CID2 0x92).</summary>
    public static ManagementInfo ParseManagement(byte[] info)
    {
        var r = new PayloadReader(info, 1);
        double chargeV = r.Kilo();
        double dischargeV = r.Kilo();
        double chargeI = r.Amp();
        double dischargeI = r.Amp();
        byte status = r.U8();
        return new ManagementInfo
        {
            ChargeVoltageLimit = chargeV,
            DischargeVoltageLimit = dischargeV,
            ChargeCurrentLimit = chargeI,
            DischargeCurrentLimit = dischargeI,
            ChargeEnable = (status & 0x80) != 0,
            DischargeEnable = (status & 0x40) != 0,
            ChargeImmediately2 = (status & 0x20) != 0,
            ChargeImmediately1 = (status & 0x10) != 0,
            FullChargeRequest = (status & 0x08) != 0
        };
    }

    /// <summary>Manufacturer info (CID2 0x51): device name, software version, manufacturer.</summary>
    public static (string DeviceName, string SoftwareVersion, string Manufacturer) ParseManufacturer(byte[] info)
    {
        if (info.Length < 12) return ("", "", "");
        string dev = Encoding.ASCII.GetString(info, 0, 10).Trim('\0', ' ');
        string ver = $"{info[10]}.{info[11]}";
        string man = info.Length > 12 ? Encoding.ASCII.GetString(info, 12, info.Length - 12).Trim('\0', ' ') : "";
        return (dev, ver, man);
    }

    /// <summary>Module serial number (CID2 0x93): 1 command byte + 16 ASCII chars.</summary>
    public static string ParseSerialNumber(byte[] info)
    {
        if (info.Length < 17) return "";
        return Encoding.ASCII.GetString(info, 1, 16).Trim('\0', ' ');
    }
}
