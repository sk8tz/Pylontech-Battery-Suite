using Android.App;
using Android.Runtime;
using Avalonia;
using Avalonia.Android;
using PylonUpdater.App;
using PylonUpdater.Core.Transport;
using AvaApp = PylonUpdater.App.App;

namespace PylonUpdater.Android;

[Application]
public class MainApplication(nint javaReference, JniHandleOwnership transfer)
    : AvaloniaAndroidApplication<AvaApp>(javaReference, transfer)
{
    protected override AppBuilder CustomizeAppBuilder(AppBuilder builder)
    {
        // Raw serial flashing is unavailable on Android → monitor mode.
        AppServices.TransportFactory = new MonitorOnlyTransportFactory();
        return base.CustomizeAppBuilder(builder).WithInterFont();
    }
}
