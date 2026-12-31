// SPDX-License-Identifier: GPL-3.0-or-later
using Avalonia.Controls;
using OpenUSBStudio.Presentation;

namespace OpenUSBStudio.Desktop.Views;

public partial class OverviewView : UserControl
{
    public OverviewView()
    {
        InitializeComponent();
        Recent.RowActivated += () => (DataContext as OverviewViewModel)?.InspectSelected();
    }
}
