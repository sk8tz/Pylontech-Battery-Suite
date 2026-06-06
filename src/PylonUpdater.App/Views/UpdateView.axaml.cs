using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using PylonUpdater.App.ViewModels;

namespace PylonUpdater.App.Views;

public partial class UpdateView : UserControl
{
    public UpdateView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is UpdateViewModel vm)
                vm.PickFirmwareFileAsync = PickAsync;
        };
    }

    private async void OnCopyLog(object? sender, RoutedEventArgs e)
        => await ClipboardHelper.CopyAsync(this, (DataContext as UpdateViewModel)?.LogText);

    private async Task<string?> PickAsync()
    {
        var top = TopLevel.GetTopLevel(this);
        if (top is null) return null;
        var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Select firmware",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("Firmware") { Patterns = ["*.bin", "*.zip"] },
                new FilePickerFileType("All files") { Patterns = ["*"] }
            ]
        });
        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }
}
