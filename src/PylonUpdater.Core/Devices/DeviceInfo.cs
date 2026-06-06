using System.Text.RegularExpressions;
using PylonUpdater.Core.Config;

namespace PylonUpdater.Core.Devices;

/// <summary>Key/value device information scraped from the console "info" response.</summary>
public sealed class DeviceInfo
{
    private readonly Dictionary<string, string> _values = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyDictionary<string, string> Values => _values;

    public string? this[string key] => _values.TryGetValue(key, out var v) ? v : null;

    public string DeviceName => this["Device name"] ?? "";
    public string Board => this["Board"] ?? "";
    public string Barcode => this["Barcode"] ?? "";
    public string SoftVersion => this["soft_version"] ?? "";

    /// <summary>Applies each field's regex to the raw response, storing the captured value.</summary>
    public static DeviceInfo Parse(string response, IEnumerable<DeviceInfoField> fields)
    {
        var info = new DeviceInfo();
        foreach (var field in fields)
        {
            if (string.IsNullOrEmpty(field.Regex)) continue;
            var match = Regex.Match(response, field.Regex);
            if (match.Success)
                info._values[field.Key] = match.Value.Trim();
        }
        return info;
    }
}
