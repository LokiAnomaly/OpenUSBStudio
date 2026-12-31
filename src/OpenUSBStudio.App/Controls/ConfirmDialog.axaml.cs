// SPDX-License-Identifier: GPL-3.0-or-later
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace OpenUSBStudio.Desktop.Controls;

/// <summary>Confirmation that needs a ticked box. The caller disables the content behind it.</summary>
public partial class ConfirmDialog : UserControl
{
    private TaskCompletionSource<bool>? _pending;

    public ConfirmDialog() => InitializeComponent();

    public Task<bool> ShowAsync(string title, string message, string acknowledgement, string action)
    {
        if (_pending != null) throw new InvalidOperationException("A confirmation is already open.");
        Heading.Text = title;
        Message.Text = message;
        AcknowledgeText.Text = acknowledgement;
        ActionButton.Content = action;
        Acknowledge.IsChecked = false;
        IsVisible = true;
        // Focus only takes once the dialog has been laid out.
        Dispatcher.UIThread.Post(() => CancelButton.Focus());
        _pending = new TaskCompletionSource<bool>();
        return _pending.Task;
    }

    private void Close(bool confirmed)
    {
        IsVisible = false;
        var pending = _pending;
        _pending = null;
        pending?.SetResult(confirmed);
    }

    private void OnAcknowledgeChanged(object? sender, RoutedEventArgs e) =>
        ActionButton.IsEnabled = Acknowledge.IsChecked == true;

    private void OnAction(object? sender, RoutedEventArgs e) => Close(Acknowledge.IsChecked == true);

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(false);
}
