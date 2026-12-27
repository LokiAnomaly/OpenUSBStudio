// SPDX-License-Identifier: GPL-3.0-or-later
using System.Windows;
using OpenUSBStudio.Presentation;

namespace OpenUSBStudio.Desktop;

public partial class MainWindow : Window
{
    public MainWindow(ShellViewModel shell)
    {
        InitializeComponent();
        DataContext = shell;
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
