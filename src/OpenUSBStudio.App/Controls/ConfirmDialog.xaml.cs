// SPDX-License-Identifier: GPL-3.0-or-later
using System.Windows;
using System.Windows.Controls;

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
        Visibility = Visibility.Visible;
        CancelButton.Focus();
        _pending = new TaskCompletionSource<bool>();
        return _pending.Task;
    }

    private void Close(bool confirmed)
    {
        Visibility = Visibility.Collapsed;
        var pending = _pending;
        _pending = null;
        pending?.SetResult(confirmed);
    }

    private void OnAcknowledgeChanged(object sender, RoutedEventArgs e) =>
        ActionButton.IsEnabled = Acknowledge.IsChecked == true;

    private void OnAction(object sender, RoutedEventArgs e) => Close(Acknowledge.IsChecked == true);

    private void OnCancel(object sender, RoutedEventArgs e) => Close(false);
}
