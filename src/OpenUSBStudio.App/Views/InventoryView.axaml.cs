// SPDX-License-Identifier: GPL-3.0-or-later
using Avalonia.Controls;
using OpenUSBStudio.Presentation;

namespace OpenUSBStudio.Desktop.Views;

public partial class InventoryView : UserControl
{
    public InventoryView()
    {
        InitializeComponent();
        Devices.RowActivated += () => (DataContext as InventoryViewModel)?.InspectCommand.Execute(null);
        DataContextChanged += (_, _) => Devices.RowMenu = DataContext is InventoryViewModel model ? BuildMenu(model) : null;
    }

    private static ContextMenu BuildMenu(InventoryViewModel model)
    {
        MenuItem DeviceItem(string header, string action) =>
            new() { Header = header, Command = model.ActionCommand, CommandParameter = action };
        return new ContextMenu
        {
            Items =
            {
                new MenuItem { Header = "Inspect", Command = model.InspectCommand },
                new MenuItem { Header = "Copy instance ID", Command = model.CopyInstanceIdCommand },
                new MenuItem { Header = "Copy row", Command = model.CopyRowCommand },
                new Separator(),
                DeviceItem("Eject…", "Eject"),
                DeviceItem("Enable…", "Enable"),
                DeviceItem("Disable…", "Disable"),
                DeviceItem("Uninstall…", "Uninstall"),
            },
        };
    }
}
