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

    public void ShowError(string message) => Info.Show(Severity.Critical, "Something went wrong", message);
}
