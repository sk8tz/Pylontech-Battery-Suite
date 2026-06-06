using System.Text.Json;
using System.Text.Json.Serialization;

namespace PylonUpdater.Core.Monitoring;

/// <summary>Stack summary in the exact JSON shape the original <c>prepareJsonOutput</c> emitted.</summary>
public sealed class StackSummaryDto
{
    [JsonPropertyName("soc")] public int Soc { get; init; }
    [JsonPropertyName("temp")] public int Temp { get; init; }
    [JsonPropertyName("currentDC")] public long CurrentDC { get; init; }
    [JsonPropertyName("avgVoltage")] public long AvgVoltage { get; init; }
    [JsonPropertyName("baseState")] public string BaseState { get; init; } = "";
    [JsonPropertyName("batteryCount")] public int BatteryCount { get; init; }
    [JsonPropertyName("powerDC")] public long PowerDC { get; init; }
    [JsonPropertyName("estPowerAC")] public long EstPowerAc { get; init; }
    [JsonPropertyName("isNormal")] public bool IsNormal { get; init; }
}

public static class MonitoringJson
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = false };

    public static StackSummaryDto ToSummary(this BatteryStack s) => new()
    {
        Soc = s.Soc,
        Temp = s.Temp,
        CurrentDC = s.CurrentDC,
        AvgVoltage = s.AvgVoltage,
        BaseState = s.BaseState,
        BatteryCount = s.BatteryCount,
        PowerDC = s.PowerDC,
        EstPowerAc = s.EstPowerAc,
        IsNormal = s.IsNormal
    };

    /// <summary>JSON identical in shape to the original web endpoint (<c>/jsonOut</c>).</summary>
    public static string ToJson(this BatteryStack stack) => JsonSerializer.Serialize(stack.ToSummary(), Options);
}
