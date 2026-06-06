using Avalonia.Controls;
using Avalonia.Threading;
using Huskui.Avalonia.Controls;
using Huskui.Avalonia.Models;
using PylonUpdater.App.ViewModels;

namespace PylonUpdater.App.Views;

public partial class ShellView : UserControl
{
    public ShellView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (DataContext is not ShellViewModel vm) return;
        vm.Post = a => Dispatcher.UIThread.Post(a);
        vm.Update.Post = a => Dispatcher.UIThread.Post(a);
        vm.Monitor.Post = a => Dispatcher.UIThread.Post(a);
        vm.Cells.Post = a => Dispatcher.UIThread.Post(a);
        vm.Console.Post = a => Dispatcher.UIThread.Post(a);
        vm.NotifyRequested -= OnNotify;
        vm.NotifyRequested += OnNotify;
    }

    private void OnNotify(Notification n)
    {
        var surface = AppSurface.GetAppSurface(this);
        surface?.PopGrowl(new GrowlItem
        {
            Level = n.Level switch
            {
                NotifyLevel.Success => GrowlLevel.Success,
                NotifyLevel.Warning => GrowlLevel.Warning,
                NotifyLevel.Danger => GrowlLevel.Danger,
                _ => GrowlLevel.Information
            },
            Title = n.Title,
            Content = n.Message
        });
    }
}
