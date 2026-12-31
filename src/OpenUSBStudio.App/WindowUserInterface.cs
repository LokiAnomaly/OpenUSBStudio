// SPDX-License-Identifier: GPL-3.0-or-later
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using OpenUSBStudio.Presentation;

namespace OpenUSBStudio.Desktop;

/// <summary>Dialogs and notices, on the main window.</summary>
public sealed class WindowUserInterface : IUserInterface
{
    public MainWindow? Window { get; set; }

    public Task<bool> ConfirmAsync(string title, string message, string acknowledgement, string action) =>
        Window?.ConfirmAsync(title, message, acknowledgement, action) ?? Task.FromResult(false);

    public async Task<string?> PickSaveFileAsync(string suggestedName, string filter)
    {
        if (Window is null) return null;
        // The dialog adds the extension of the chosen type, so the name goes in without one.
        var file = await Window.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = Path.GetFileNameWithoutExtension(suggestedName),
            DefaultExtension = Path.GetExtension(suggestedName).TrimStart('.'),
            FileTypeChoices = Types(filter),
        });
        return file?.TryGetLocalPath();
    }

    public async Task<string?> PickOpenFileAsync(string filter)
    {
        if (Window is null) return null;
        var files = await Window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            FileTypeFilter = Types(filter),
        });
        return files.Count == 0 ? null : files[0].TryGetLocalPath();
    }

    /// <summary>Reads "Name|*.a;*.b|Name|*.c".</summary>
    private static List<FilePickerFileType> Types(string filter)
    {
        var parts = filter.Split('|');
        var types = new List<FilePickerFileType>();
        for (var i = 0; i + 1 < parts.Length; i += 2)
            types.Add(new FilePickerFileType(parts[i]) { Patterns = parts[i + 1].Split(';') });
        return types;
    }

    public void Notify(Severity severity, string title, string message) => Window?.Notify(severity, title, message);

    public async void Copy(string text)
    {
        if (Window?.Clipboard is not { } clipboard) return;
        // Another process can hold the clipboard open.
        try { await clipboard.SetTextAsync(text); }
        catch (Exception e) { Notify(Severity.Caution, "Not copied", e.Message); }
    }

    public void Post(Action action) => Dispatcher.UIThread.Post(action);
}
