// SPDX-License-Identifier: GPL-3.0-or-later
using System.Windows;
using OpenUSBStudio.Presentation;

namespace OpenUSBStudio.Desktop.Views;

public partial class TopologyView : System.Windows.Controls.UserControl
{
    public TopologyView() => InitializeComponent();

    // TreeView.SelectedItem cannot be bound.
    private void OnSelected(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (DataContext is TopologyViewModel model) model.Selected = e.NewValue as TreeItem;
    }
}
