// SPDX-License-Identifier: GPL-3.0-or-later
using Avalonia.Controls;
using Avalonia.Interactivity;
using OpenUSBStudio.Presentation;

namespace OpenUSBStudio.Desktop.Controls;

public partial class InfoBar : UserControl
{
    public InfoBar() => InitializeComponent();

    public void Show(Severity severity, string title, string message)
    {
        Bar.Classes.Set("success", severity == Severity.Success);
        Bar.Classes.Set("warning", severity == Severity.Caution);
        Bar.Classes.Set("error", severity == Severity.Critical);
        Glyph.Text = severity switch
        {
            Severity.Success => "\uE73E",
            Severity.Caution => "\uE7BA",
            _ => "\uEA39",
        };
        Heading.Text = title;
        Message.Text = message;
        IsVisible = true;
    }

    private void OnDismiss(object? sender, RoutedEventArgs e) => IsVisible = false;
}
