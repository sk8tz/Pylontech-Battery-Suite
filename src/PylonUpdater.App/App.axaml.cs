using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Huskui.Avalonia.Controls;
using PylonUpdater.App.ViewModels;
using PylonUpdater.App.Views;

namespace PylonUpdater.App;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        var shell = new ShellViewModel();

        switch (ApplicationLifetime)
        {
            case IClassicDesktopStyleApplicationLifetime desktop:
                desktop.MainWindow = new MainWindow { DataContext = shell };
                break;
            case ISingleViewApplicationLifetime singleView:
                // Mobile has no AppWindow, so host the shell in an AppSurface (enables toasts/growls).
                singleView.MainView = new AppSurface { Content = new ShellView { DataContext = shell } };
                break;
        }

        base.OnFrameworkInitializationCompleted();
    }
}
