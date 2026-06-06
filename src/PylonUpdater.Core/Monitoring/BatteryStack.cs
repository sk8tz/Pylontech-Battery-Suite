namespace PylonUpdater.Core.Monitoring;

/// <summary>
/// Aggregated state of a stack of battery packs. Faithful port of the ESP8266 monitor's
/// <c>batteryStack</c> struct, including the SOC/temperature selection rules and the
/// Sofar ME3000SP AC power-loss model.
/// </summary>
public sealed class BatteryStack
{
    public const int MaxBatteries = 8;

    public int BatteryCount { get; set; }
    public int Soc { get; set; }          // %  (lowest, or average while charging)
    public int Temp { get; set; }         // m°C (highest if warm, else lowest)
    public long CurrentDC { get; set; }   // mA (sum across packs)
    public long AvgVoltage { get; set; }  // mV (average)
    public string BaseState { get; set; } = ""; // Charge | Dischg | Idle | Balance | Alarm!

    public List<PylonBattery> Batteries { get; } = [];

    public bool IsNormal => Batteries.All(b => !b.IsPresent || b.IsNormal);

    /// <summary>DC power in watts (currentDC * avgVoltage).</summary>
    public long PowerDC => (long)((CurrentDC / 1000.0) * (AvgVoltage / 1000.0));

    /// <summary>Estimated AC-side power in watts, modelling Sofar ME3000SP conversion losses.</summary>
    public long EstPowerAc
    {
        get
        {
            double dc = PowerDC;
            return dc switch
            {
                0 => 0,
                < -1000 => (long)(dc * 0.94),
                < -600 => (long)(dc * 0.90),
                < 0 => (long)(dc * 0.87),
                > 1000 => (long)(dc * 1.06),
                > 600 => (long)(dc * 1.10),
                _ => (long)(dc * 1.13)
            };
        }
    }

    // convenience accessors for display
    public double TemperatureCelsius => Temp / 1000.0;
    public double CurrentAmps => CurrentDC / 1000.0;
    public double AvgVoltageVolts => AvgVoltage / 1000.0;
}
