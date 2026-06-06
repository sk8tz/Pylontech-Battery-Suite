namespace PylonUpdater.Core.Emulation;

/// <summary>Defines a simulated battery model (used by the emulator).</summary>
public sealed record BatteryProfile(string Name, string Board, int Cells, double CapacityAh, string Specification)
{
    // Low-voltage console family. Capacities match the Pylontech "coul" values
    // (US2000C = 50, US3000C = 74, UP5000 = 100) from the maintenance-tool guidance.
    public static readonly BatteryProfile Up5000 = new("UP5000", "NF4.E2", 15, 100, "48V/100Ah");
    public static readonly BatteryProfile Us3000c = new("US3000C", "NF4.E2", 15, 74, "48V/74Ah");
    public static readonly BatteryProfile Us2000c = new("US2000C", "NF4.E2", 15, 50, "48V/50Ah");
    public static readonly BatteryProfile Us5000 = new("US5000", "NF4.E3", 16, 100, "48V/100Ah");

    public static readonly IReadOnlyList<BatteryProfile> All = [Up5000, Us3000c, Us2000c, Us5000];
}
