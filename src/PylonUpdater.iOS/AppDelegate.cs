using Avalonia;
using Avalonia.iOS;
using Foundation;
using PylonUpdater.App;
using PylonUpdater.Core.Transport;
using AvaApp = PylonUpdater.App.App;

namespace PylonUpdater.iOS;

[Register("AppDelegate")]
public partial class AppDelegate : AvaloniaAppDelegate<AvaApp>
{
    protected override AppBuilder CustomizeAppBuilder(AppBuilder builder)
    {
        // iOS cannot access raw serial ports → monitor mode only.
        AppServices.TransportFactory = new MonitorOnlyTransportFactory();
        return base.CustomizeAppBuilder(builder)
            .WithInterFont();
    }
}
