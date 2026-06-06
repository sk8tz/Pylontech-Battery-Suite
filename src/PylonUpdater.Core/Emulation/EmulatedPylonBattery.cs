using System.Globalization;
using System.Text;
using PylonUpdater.Core.Protocol.Rs485;

namespace PylonUpdater.Core.Emulation;

/// <summary>
/// A simulated UP5000 (15-cell, ~48 V, 100 Ah). State evolves with real time on a slow
/// charge/discharge sine so the app shows live, moving time-series data with no hardware.
/// Produces both text-console responses (pwr/bat/soh/info) and V2.8 binary frames (0x42/0x47/0x92/0x51/0x93).
/// </summary>
public sealed class EmulatedPylonBattery
{
    private readonly BatteryProfile _profile;
    private readonly int Cells;
    private readonly double TotalCapacityAh;
    private readonly DateTime _start = DateTime.UtcNow;
    private readonly double[] _cellBias;
    private readonly int _address;

    public EmulatedPylonBattery(BatteryProfile profile, int address = 2)
    {
        _profile = profile;
        Cells = profile.Cells;
        TotalCapacityAh = profile.CapacityAh;
        _address = address;
        var rng = new Random(5000 + profile.Name.GetHashCode());
        _cellBias = new double[Cells];
        for (int i = 0; i < Cells; i++) _cellBias[i] = (rng.NextDouble() - 0.5) * 0.012; // ±6 mV imbalance
    }

    private double ElapsedSeconds => (DateTime.UtcNow - _start).TotalSeconds;

    // --- live state (period ~120 s) ---
    private double Phase => 2 * Math.PI * ElapsedSeconds / 120.0;
    public double SocFraction => Math.Clamp(0.55 + 0.35 * Math.Sin(Phase), 0.05, 0.99);
    public int SocPercent => (int)Math.Round(SocFraction * 100);
    public double CurrentA => 30.0 * Math.Cos(Phase);            // + charging, − discharging
    public double CellVoltage(int i) => 3.20 + 0.25 * SocFraction + _cellBias[i];
    public double PackVoltage => Enumerable.Range(0, Cells).Sum(CellVoltage);
    public double TemperatureC => 22.0 + 3.0 * Math.Sin(Phase / 3.0);
    public int Cycles => 42;
    public double RemainingAh => SocFraction * TotalCapacityAh;
    public string BaseState => CurrentA > 1 ? "Charge" : CurrentA < -1 ? "Dischg" : "Idle";

    private static int Mv(double v) => (int)Math.Round(v * 1000);
    private static int K10(double c) => (int)Math.Round(c * 10) + 2731; // Kelvin*10

    // ---------------------------------------------------------------- console
    public string HandleConsole(string command)
    {
        string cmd = command.Trim().ToLowerInvariant();
        return cmd switch
        {
            "logout" => "\r\npylon\r\npylon>",
            var c when c.StartsWith("login") => "\r\nlogin success\r\n$$\r\npylon_debug>",
            "info" => Info(),
            "pwr" or "pwr 1" => Pwr(),
            var c when c.StartsWith("bat") => Bat(),
            "soh" => Soh(),
            "pwrsys" or "sysinfo" or "unit" or "stat" or "log" or "time" or "help"
                => $"\r\n{cmd}: (emulated) not implemented in demo\r\nCommand completed successfully\r\n$$\r\npylon_debug>",
            _ => "\r\nCommand completed successfully\r\n$$\r\npylon>"
        };
    }

    private string Info() =>
        "\r\n@\r\n" +
        "Device address     : 1\r\n" +
        "Manufacturer       : Pylon\r\n" +
        $"Device name        : {_profile.Name}\r\n" +
        $"Board              : {_profile.Board}\r\n" +
        $"Barcode            : {_profile.Name}DEMO0001 \r\n" +
        $"Specification      : {_profile.Specification}\r\n" +
        $"Cell Number        : {Cells}\r\n" +
        "Soft  version      : B51.2\r\n" +
        "Release Date       : 2023-06-01\r\n" +
        "Command completed successfully\r\n$$\r\npylon_debug>";

    private string Pwr()
    {
        var sb = new StringBuilder("\r\n@\r\n");
        sb.Append("Power Volt Curr Tempr Tlow Thigh Vlow Vhigh Base.St Volt.St Curr.St Temp.St Coulomb LC. St Time B.V.St B.T.St\r\r\n");
        int t = K10(TemperatureC) - 2731; // back to m°C? pwr uses m°C raw (e.g. 36000). Use °C*1000.
        int tempMilli = (int)Math.Round(TemperatureC * 1000);
        int vlow = Mv(Enumerable.Range(0, Cells).Min(CellVoltage));
        int vhigh = Mv(Enumerable.Range(0, Cells).Max(CellVoltage));
        string time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        sb.Append(CultureInfo.InvariantCulture,
            $"1 {Mv(PackVoltage)} {(int)Math.Round(CurrentA * 1000)} {tempMilli} {tempMilli} {tempMilli} {vlow} {vhigh} {BaseState} Normal Normal Normal {SocPercent}% OFF {time} Normal Normal\r\r\n");
        sb.Append("Command completed successfully\r\n$$\r\npylon>");
        return sb.ToString();
    }

    private string Bat()
    {
        var sb = new StringBuilder("\r\n@\r\n");
        sb.Append("Battery Volt Curr Tempr Base State Volt. State Curr. State Temp. State Coulomb\r\r\n");
        int tempMilli = (int)Math.Round(TemperatureC * 1000);
        int curMilli = (int)Math.Round(CurrentA * 1000 / Cells);
        int capPerCell = (int)Math.Round(RemainingAh * 1000); // mAH
        for (int i = 0; i < Cells; i++)
            sb.Append(CultureInfo.InvariantCulture,
                $"{i} {Mv(CellVoltage(i))} {curMilli} {tempMilli} {BaseState} Normal Normal Normal {SocPercent}% {capPerCell} mAH\r\r\n");
        sb.Append("Command completed successfully\r\n$$\r\npylon>");
        return sb.ToString();
    }

    private string Soh()
    {
        var sb = new StringBuilder("\r\n@\r\nBattery Voltage SOHCount SOHStatus\r\r\n");
        for (int i = 0; i < Cells; i++)
            sb.Append(CultureInfo.InvariantCulture, $"{i} {Mv(CellVoltage(i))} 0 Normal\r\r\n");
        sb.Append("Command completed successfully\r\n$$\r\npylon>");
        return sb.ToString();
    }

    // ---------------------------------------------------------------- RS485 binary
    /// <summary>Builds a response frame for the given request CID2, or null if unhandled.</summary>
    public byte[]? HandleProtocol(int cid2)
    {
        string? infoHex = cid2 switch
        {
            0x42 => AnalogHex(),
            0x47 => SystemParamsHex(),
            0x92 => ManagementHex(),
            0x51 => ManufacturerHex(),
            0x93 => SerialHex(),
            _ => null
        };
        return infoHex is null ? null : PylonFrame.Encode(_address, 0x00, infoHex);
    }

    private string AnalogHex()
    {
        var sb = new StringBuilder();
        U8(sb, 0x11);            // info flag
        U8(sb, 1);               // number of modules
        U8(sb, Cells);           // cells
        for (int i = 0; i < Cells; i++) U16(sb, Mv(CellVoltage(i)));
        U8(sb, 5);               // number of temperatures (1 BMS avg + 4 grouped)
        U16(sb, K10(TemperatureC));
        for (int i = 0; i < 4; i++) U16(sb, K10(TemperatureC));
        U16(sb, (int)Math.Round(CurrentA * 10));   // current A*10 (signed)
        U16(sb, Mv(PackVoltage));                  // voltage mV
        U16(sb, 0);                                // RemainingCapacity1 (unused; UDI>2)
        U8(sb, 4);                                 // UserDefinedItems > 2
        U16(sb, 0);                                // TotalCapacity1 (unused)
        U16(sb, Cycles);                           // cycle number
        U24(sb, (int)Math.Round(RemainingAh * 1000)); // RemainingCapacity2 (mAh)
        U24(sb, (int)Math.Round(TotalCapacityAh * 1000)); // TotalCapacity2
        return sb.ToString();
    }

    private string SystemParamsHex()
    {
        var sb = new StringBuilder();
        U8(sb, 0x00);
        U16(sb, Mv(3.50)); U16(sb, Mv(2.80)); U16(sb, Mv(2.50));      // cell high/low/under
        U16(sb, K10(50)); U16(sb, K10(0));                            // charge high/low temp
        U16(sb, 1000);                                                // charge current limit A*10
        U16(sb, Mv(54.0)); U16(sb, Mv(45.0)); U16(sb, Mv(40.0));      // module high/low/under
        U16(sb, K10(60)); U16(sb, K10(-10));                          // discharge high/low temp
        U16(sb, 1000);                                                // discharge current limit A*10
        return sb.ToString();
    }

    private string ManagementHex()
    {
        var sb = new StringBuilder();
        U8(sb, 0x00);
        U16(sb, Mv(53.25)); U16(sb, Mv(45.0));   // charge/discharge voltage limit (/1000)
        U16(sb, 1000); U16(sb, 1000);            // charge/discharge current limit A*10
        U8(sb, 0xC0);                            // ChargeEnable + DischargeEnable
        return sb.ToString();
    }

    private string ManufacturerHex()
    {
        var sb = new StringBuilder();
        Ascii(sb, _profile.Name, 10);
        U8(sb, 2); U8(sb, 1);            // software version 2.1
        Ascii(sb, "Pylon", 5);
        return sb.ToString();
    }

    private string SerialHex()
    {
        var sb = new StringBuilder();
        U8(sb, 0x00);
        Ascii(sb, (_profile.Name + "DEMO000001"), 16);
        return sb.ToString();
    }

    private static void U8(StringBuilder sb, int v) => sb.Append((v & 0xFF).ToString("X2", CultureInfo.InvariantCulture));
    private static void U16(StringBuilder sb, int v) => sb.Append((v & 0xFFFF).ToString("X4", CultureInfo.InvariantCulture));
    private static void U24(StringBuilder sb, int v) => sb.Append((v & 0xFFFFFF).ToString("X6", CultureInfo.InvariantCulture));
    private static void Ascii(StringBuilder sb, string s, int len)
    {
        for (int i = 0; i < len; i++)
            U8(sb, i < s.Length ? s[i] : 0);
    }
}
