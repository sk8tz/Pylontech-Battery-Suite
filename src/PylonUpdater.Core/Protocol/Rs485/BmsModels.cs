namespace PylonUpdater.Core.Protocol.Rs485;

/// <summary>Analog values for one battery module (0x42). Units: V, A, °C, Ah.</summary>
public sealed class ModuleAnalog
{
    public int Index { get; init; }
    public double[] CellVoltages { get; init; } = [];
    public double AverageBmsTemperature { get; init; }
    public double[] Temperatures { get; init; } = [];
    public double Current { get; init; }
    public double Voltage { get; init; }
    public double RemainingCapacity { get; init; }
    public double TotalCapacity { get; init; }
    public int CycleNumber { get; init; }

    public double Power => Current * Voltage;                       // W
    public double StateOfCharge => TotalCapacity > 0 ? RemainingCapacity / TotalCapacity : 0; // 0..1
    public double CellMin => CellVoltages.Length == 0 ? 0 : CellVoltages.Min();
    public double CellMax => CellVoltages.Length == 0 ? 0 : CellVoltages.Max();
    public double CellDeltaMv => (CellMax - CellMin) * 1000.0;
}

/// <summary>All modules' analog values + system totals (0x42 broadcast).</summary>
public sealed class AnalogSnapshot
{
    public List<ModuleAnalog> Modules { get; init; } = [];
    public double TotalPower => Modules.Sum(m => m.Power);
    public double TotalRemaining => Modules.Sum(m => m.RemainingCapacity);
    public double TotalCapacity => Modules.Sum(m => m.TotalCapacity);
    public double StateOfCharge => TotalCapacity > 0 ? TotalRemaining / TotalCapacity : 0;
    public double Voltage => Modules.Count > 0 ? Modules.Average(m => m.Voltage) : 0;
    public double Current => Modules.Sum(m => m.Current);
}

/// <summary>System limit parameters (0x47).</summary>
public sealed class SystemParameters
{
    public double CellHighVoltageLimit { get; init; }
    public double CellLowVoltageLimit { get; init; }
    public double CellUnderVoltageLimit { get; init; }
    public double ChargeHighTemperatureLimit { get; init; }
    public double ChargeLowTemperatureLimit { get; init; }
    public double ChargeCurrentLimit { get; init; }
    public double ModuleHighVoltageLimit { get; init; }
    public double ModuleLowVoltageLimit { get; init; }
    public double ModuleUnderVoltageLimit { get; init; }
    public double DischargeHighTemperatureLimit { get; init; }
    public double DischargeLowTemperatureLimit { get; init; }
    public double DischargeCurrentLimit { get; init; }
}

/// <summary>Charge/discharge management info + status flags (0x92).</summary>
public sealed class ManagementInfo
{
    public double ChargeVoltageLimit { get; init; }
    public double DischargeVoltageLimit { get; init; }
    public double ChargeCurrentLimit { get; init; }
    public double DischargeCurrentLimit { get; init; }
    public bool ChargeEnable { get; init; }
    public bool DischargeEnable { get; init; }
    public bool ChargeImmediately1 { get; init; }
    public bool ChargeImmediately2 { get; init; }
    public bool FullChargeRequest { get; init; }
    public bool ShouldCharge => ChargeImmediately1 || ChargeImmediately2 || FullChargeRequest;
}
