using Avalonia.Controls;
using Avalonia.Input.Platform;

namespace PylonUpdater.App;

/// <summary>Small helper to copy text to the clipboard from a view (per-item copy action icons).</summary>
public static class ClipboardHelper
{
    public static async Task CopyAsync(Control? from, string? text)
    {
        if (from is null || string.IsNullOrEmpty(text)) return;
        var clipboard = TopLevel.GetTopLevel(from)?.Clipboard;
        if (clipboard is not null)
            await clipboard.SetTextAsync(text);
    }
}
