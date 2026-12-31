// SPDX-License-Identifier: GPL-3.0-or-later
using Avalonia.Controls;
using OpenUSBStudio.Presentation;

namespace OpenUSBStudio.Desktop;

public partial class MainWindow : Window
{
    // Needed by the XAML loader and the designer.
    public MainWindow() => InitializeComponent();

    public MainWindow(ShellViewModel shell) : this()
    {
        DataContext = shell;
        Activated += (_, _) => Classes.Set("inactive", false);
        Deactivated += (_, _) => Classes.Set("inactive", true);
    }

    public void ShowError(string message) => Notify(Severity.Critical, "Something went wrong", message);

    public void Notify(Severity severity, string title, string message) => Info.Show(severity, title, message);

    public async Task<bool> ConfirmAsync(string title, string message, string acknowledgement, string action)
    {
        Shell.IsEnabled = false;
        try { return await Confirm.ShowAsync(title, message, acknowledgement, action); }
        finally { Shell.IsEnabled = true; }
    }
}
