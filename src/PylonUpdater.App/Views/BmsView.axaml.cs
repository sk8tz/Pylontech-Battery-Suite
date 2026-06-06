using Avalonia.Controls;
using Avalonia.Threading;
using PylonUpdater.App.ViewModels;

namespace PylonUpdater.App.Views;

public partial class BmsView : UserControl
{
    public BmsView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is BmsViewModel vm)
                vm.Post = a => Dispatcher.UIThread.Post(a);
        };
    }
}
