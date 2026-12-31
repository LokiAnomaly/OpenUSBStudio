// SPDX-License-Identifier: GPL-3.0-or-later
using System.ComponentModel;
using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Interactivity;
using OpenUSBStudio.Presentation;

namespace OpenUSBStudio.Desktop.Views;

public partial class AboutView : UserControl
{
    public AboutView()
    {
        InitializeComponent();
        // Read on first opening: most visits never look.
        Licenses.Expanding += (_, _) => ShowLicenses();
        if (!Program.SmokeTest) return;
        ShowLicenses();
        Licenses.IsExpanded = true; // lays out the license text too
    }

    private void ShowLicenses() =>
        LicenseText.ItemsSource ??=
            $"Notices\n\n{ReadText("NOTICE.txt")}\n\n{ReadText("LICENSE")}\n\n{ReadText("THIRD-PARTY-LICENSES.txt")}"
                .ReplaceLineEndings("\n").Split("\n\n", StringSplitOptions.RemoveEmptyEntries);

    private static string ReadText(string name)
    {
        using var reader = new StreamReader(typeof(AboutView).Assembly.GetManifestResourceStream(name)!);
        return reader.ReadToEnd();
    }

    private void OnOpenProject(object? sender, RoutedEventArgs e) => Open(AboutViewModel.ProjectUrl);

    private void OnOpenRelease(object? sender, RoutedEventArgs e) =>
        Open((DataContext as AboutViewModel)?.Updates.ReleaseUrl);

    private void OnOpenData(object? sender, RoutedEventArgs e) => Open((DataContext as AboutViewModel)?.DataFolder);

    private void Open(string? target)
    {
        if (target is null) return;
        // There may be no program registered for links.
        try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); }
        catch (Win32Exception e)
        {
            (TopLevel.GetTopLevel(this) as MainWindow)?.Notify(Severity.Caution, "Could not open", e.Message);
        }
    }
}
