// SPDX-License-Identifier: GPL-3.0-or-later
using System.Windows;
using System.Windows.Controls;
using OpenUSBStudio.Presentation;

namespace OpenUSBStudio.Desktop.Controls;

public partial class InfoBar : UserControl
{
    public InfoBar() => InitializeComponent();

    public void Show(Severity severity, string title, string message)
    {
        var (kind, glyph) = severity switch
        {
            Severity.Success => ("Success", "\uE73E"),
            Severity.Caution => ("Caution", "\uE7BA"),
            _ => ("Critical", "\uEA39"),
        };
        Bar.SetResourceReference(Border.BackgroundProperty, $"SystemFillColor{kind}BackgroundBrush");
        Glyph.SetResourceReference(TextBlock.ForegroundProperty, $"SystemFillColor{kind}Brush");
        Glyph.Text = glyph;
        Heading.Text = title;
        Message.Text = message;
        Visibility = Visibility.Visible;
    }

    private void OnDismiss(object sender, RoutedEventArgs e) => Visibility = Visibility.Collapsed;
}
