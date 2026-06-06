using System.Globalization;
using System.Text;
using PylonUpdater.Core.Monitoring;

namespace PylonUpdater.Core.Logging;

/// <summary>
/// Time-series CSV logger for monitored stack data — an open, Excel-free way to record battery
/// history for later analysis (Grafana, spreadsheets, etc.). One row per poll.
/// </summary>
public sealed class MonitorCsvLogger
{
    private readonly Lock _gate = new();
    private readonly string _path;

    public string Path => _path;

    public MonitorCsvLogger(string? path = null)
    {
        _path = path ?? System.IO.Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "PylonUpdater", "logs", $"monitor-{DateTime.Now:yyyyMMdd-HHmmss}.csv");
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(_path)!);
    }

    public void Append(BatteryStack s)
    {
        lock (_gate)
        {
            bool exists = File.Exists(_path);
            using var w = new StreamWriter(_path, append: true, Encoding.UTF8);
            if (!exists)
                w.WriteLine("Timestamp,Soc,BaseState,Current_A,AvgVoltage_V,Temp_C,PowerDC_W,EstPowerAC_W,BatteryCount,IsNormal");
            var c = CultureInfo.InvariantCulture;
            w.WriteLine(string.Join(',',
                DateTimeOffset.Now.ToString("o", c),
                s.Soc.ToString(c),
                s.BaseState,
                s.CurrentAmps.ToString("F2", c),
                s.AvgVoltageVolts.ToString("F2", c),
                s.TemperatureCelsius.ToString("F1", c),
                s.PowerDC.ToString(c),
                s.EstPowerAc.ToString(c),
                s.BatteryCount.ToString(c),
                s.IsNormal ? "true" : "false"));
        }
    }
}
