using Avalonia.Markup.Xaml;
using Huskui.Avalonia.Controls;

namespace PylonUpdater.App.Views;

public partial class MainWindow : AppWindow
{
    public MainWindow() => AvaloniaXamlLoader.Load(this);
}
