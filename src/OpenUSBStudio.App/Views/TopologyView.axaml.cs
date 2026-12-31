// SPDX-License-Identifier: GPL-3.0-or-later
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.VisualTree;
using OpenUSBStudio.Presentation;

namespace OpenUSBStudio.Desktop.Views;

public partial class TopologyView : UserControl
{
    public TopologyView()
    {
        InitializeComponent();
        // A row with children marks the event as handled when it expands or collapses.
        Tree.AddHandler(DoubleTappedEvent, OnDoubleTapped, handledEventsToo: true);
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (e.Source is not Visual source || source.FindAncestorOfType<ToggleButton>(true) != null) return;
        if (source.FindAncestorOfType<TreeViewItem>(true)?.DataContext is not TreeItem item) return;
        if (item.Node.InstanceId is null || DataContext is not TopologyViewModel model) return;

        // Opening the Inspector should leave the tree as it was.
        if (e.Handled && item.Children.Count > 0) item.IsExpanded = !item.IsExpanded;
        model.Selected = item;
        model.InspectCommand.Execute(null);
        e.Handled = true;
    }
}
