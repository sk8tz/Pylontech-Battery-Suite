namespace PylonUpdater.Core.Monitoring;

/// <summary>
/// One battery pack as reported by the console <c>pwr</c> command. Faithful port of the
/// ESP8266 monitor's <c>pylonBattery</c> struct (Pylontech-Battery-Monitoring).
/// Units match the firmware: voltages mV, currents mA (negative = discharge), temps m°C.
/// </summary>
public sealed class PylonBattery
{
    public int Index { get; init; }
    public bool IsPresent { get; set; }

    public long Soc { get; set; }          // %
    public long Voltage { get; set; }      // mV
    public long Current { get; set; }      // mA (negative = discharging)
    public long Tempr { get; set; }        // m°C (BMS/case)
    public long CellTempLow { get; set; }  // m°C
    public long CellTempHigh { get; set; } // m°C
    public long CellVoltLow { get; set; }  // mV
    public long CellVoltHigh { get; set; } // mV

    public string BaseState { get; set; } = "";    // Charge | Dischg | Idle | Balance | Absent
    public string VoltageState { get; set; } = ""; // Normal
    public string CurrentState { get; set; } = ""; // Normal
    public string TempState { get; set; } = "";    // Normal
    public string Time { get; set; } = "";         // 2019-06-08 04:00:29
    public string BVSt { get; set; } = "";         // battery voltage state
    public string BTSt { get; set; } = "";         // battery temperature state

    public bool IsCharging => BaseState == "Charge";
    public bool IsDischarging => BaseState == "Dischg";
    public bool IsIdle => BaseState == "Idle";
    public bool IsBalancing => BaseState == "Balance";

    // Treat an unreported (empty) state as Normal so models that omit B.V.St/B.T.St aren't flagged.
    private static bool Ok(string s) => s is "" or "Normal";

    public bool IsNormal =>
        (IsCharging || IsDischarging || IsIdle || IsBalancing)
        && Ok(VoltageState) && Ok(CurrentState) && Ok(TempState) && Ok(BVSt) && Ok(BTSt);

    // convenience accessors for display
    public double VoltageVolts => Voltage / 1000.0;
    public double CurrentAmps => Current / 1000.0;
    public double TemperatureCelsius => Tempr / 1000.0;
    public double CellVoltLowV => CellVoltLow / 1000.0;
    public double CellVoltHighV => CellVoltHigh / 1000.0;
}
