using PylonUpdater.Core.Config;
using PylonUpdater.Core.Transport;

namespace PylonUpdater.App;

/// <summary>
/// Tiny composition root. Each platform head sets <see cref="TransportFactory"/> before
/// starting Avalonia (desktop → System.IO.Ports; mobile → monitor-only).
/// </summary>
public static class AppServices
{
    public static ISerialTransportFactory TransportFactory { get; set; } = new MonitorOnlyTransportFactory();

    public static PylonConfig Config { get; set; } = LoadConfig();

    private static PylonConfig LoadConfig()
    {
        try
        {
            string path = Path.Combine(AppContext.BaseDirectory, "config", "pylon-config.json");
            if (File.Exists(path)) return PylonConfig.Load(path);
        }
        catch { /* fall back to defaults */ }
        return PylonConfig.Default();
    }
}
