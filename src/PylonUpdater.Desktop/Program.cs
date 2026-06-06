using Avalonia;
using PylonUpdater.App;
using PylonUpdater.Serial;

namespace PylonUpdater.Desktop;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // Desktop can flash real COM ports.
        AppServices.TransportFactory = new SystemIoPortsTransportFactory();
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App.App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
