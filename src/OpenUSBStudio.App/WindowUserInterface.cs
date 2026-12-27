// SPDX-License-Identifier: GPL-3.0-or-later
using System.Windows;
using Microsoft.Win32;
using OpenUSBStudio.Presentation;

namespace OpenUSBStudio.Desktop;

/// <summary>Dialogs and notices, on the main window.</summary>
public sealed class WindowUserInterface : IUserInterface
{
    public MainWindow? Window { get; set; }

    public Task<bool> ConfirmAsync(string title, string message, string acknowledgement, string action) =>
        Window?.ConfirmAsync(title, message, acknowledgement, action) ?? Task.FromResult(false);

    public string? PickSaveFile(string suggestedName, string filter)
    {
        var dialog = new SaveFileDialog { FileName = suggestedName, Filter = filter };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    public string? PickOpenFile(string filter)
    {
        var dialog = new OpenFileDialog { Filter = filter };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    public void Notify(Severity severity, string title, string message) => Window?.Notify(severity, title, message);

    public void Copy(string text)
    {
        // Another process can hold the clipboard open.
        try { Clipboard.SetText(text); }
        catch (System.Runtime.InteropServices.COMException e) { Notify(Severity.Caution, "Not copied", e.Message); }
    }

    public void Post(Action action) => Application.Current?.Dispatcher.BeginInvoke(action);
}
