using Avalonia.Controls;
using Avalonia.Interactivity;
using PylonUpdater.App.ViewModels;

namespace PylonUpdater.App.Views;

public partial class MonitorView : UserControl
{
    public MonitorView() => InitializeComponent();

    private async void OnCopyJson(object? sender, RoutedEventArgs e)
        => await ClipboardHelper.CopyAsync(this, (DataContext as MonitorViewModel)?.JsonOutput);
}
