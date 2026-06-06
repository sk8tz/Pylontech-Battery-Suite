namespace PylonUpdater.Core.Monitoring;

/// <summary>One cell within a pack, from the <c>bat N</c> console command.</summary>
public sealed class Cell
{
    public int Index { get; init; }
    public long Voltage { get; init; }      // mV
    public long Current { get; init; }      // mA
    public long Temperature { get; init; }  // m°C
    public string BaseState { get; init; } = "";
    public string VoltState { get; init; } = "";
    public string CurrState { get; init; } = "";
    public string TempState { get; init; } = "";
    public int SocPercent { get; init; } = -1;     // per-cell Coulomb % (when reported)
    public long Capacity { get; init; } = -1;       // mAH (when reported)

    public double VoltageV => Voltage / 1000.0;
    public double TemperatureC => Temperature / 1000.0;
    public bool IsNormal => VoltState is "" or "Normal" && TempState is "" or "Normal";
}

/// <summary>All cells of a pack plus balance statistics (min/max/delta voltage).</summary>
public sealed class PackCells
{
    public int PackIndex { get; init; }
    public List<Cell> Cells { get; init; } = [];

    public long MinVoltage => Cells.Count == 0 ? 0 : Cells.Min(c => c.Voltage);
    public long MaxVoltage => Cells.Count == 0 ? 0 : Cells.Max(c => c.Voltage);
    /// <summary>Cell imbalance in mV (max − min). The key battery-health indicator.</summary>
    public long VoltageDeltaMv => MaxVoltage - MinVoltage;
    public long MinTemperature => Cells.Count == 0 ? 0 : Cells.Min(c => c.Temperature);
    public long MaxTemperature => Cells.Count == 0 ? 0 : Cells.Max(c => c.Temperature);
}
