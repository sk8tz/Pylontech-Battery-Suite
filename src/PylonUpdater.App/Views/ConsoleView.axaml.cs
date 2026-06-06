using Avalonia.Controls;
using Avalonia.Interactivity;
using PylonUpdater.App.ViewModels;

namespace PylonUpdater.App.Views;

public partial class ConsoleView : UserControl
{
    public ConsoleView() => InitializeComponent();

    private async void OnCopy(object? sender, RoutedEventArgs e)
        => await ClipboardHelper.CopyAsync(this, (DataContext as ConsoleViewModel)?.TerminalText);
}
