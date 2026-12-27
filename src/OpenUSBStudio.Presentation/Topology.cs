// SPDX-License-Identifier: GPL-3.0-or-later
using System.Windows.Input;
using OpenUSBStudio.Core.Identity;
using OpenUSBStudio.Core.Platform;
using OpenUSBStudio.Core.Usb;
using OpenUSBStudio.Services;

namespace OpenUSBStudio.Presentation;

public sealed class TreeItem : ViewModelBase
{
    private bool _expanded = true;
    public required string Label { get; init; }
    public string Detail { get; init; } = "";
    public required TopologyNode Node { get; init; }
    public required IReadOnlyList<TreeItem> Children { get; init; }
    public bool IsExpanded { get => _expanded; set { _expanded = value; Raise(); } }
}

public static class DescriptorText
{
    public static IEnumerable<PropertyRow> Port(PortData? port)
    {
        if (port is null) yield break;
        const string info = "IOCTL_USB_GET_NODE_CONNECTION_INFORMATION_EX";
        const string config = "Configuration descriptor, read through the hub";
        PropertyRow Row(string name, string value, string source = info) => new(name, value, source, "Direct");

        yield return Row("Port", port.Number.ToString());
        yield return Row("Port status", port.Status.ToString());
        if (port.Status == PortStatus.NoDevice) yield break;
        yield return Row("Negotiated speed", Descriptors.SpeedName(port.Speed));
        if (port.SuperSpeedCapable is { } capable)
            yield return Row("SuperSpeed capable", capable ? "Yes" : "No", "…CONNECTION_INFORMATION_EX_V2");
        if (port.Device is { } d)
        {
            yield return Row("USB version", $"{d.UsbVersion >> 8:X}.{d.UsbVersion & 0xFF:X2}");
            yield return Row("Device descriptor", $"VID {d.Vid:X4}, PID {d.Pid:X4}, release {d.DeviceVersion:X4}");
            yield return Row("Device class", $"{d.Class:X2}h/{d.SubClass:X2}h/{d.Protocol:X2}h {ClassCodes.Name(d.Class)}");
        }
        if (port.Configuration is not { } c)
        {
            yield return Row("Configuration", "Not available", config);
            yield break;
        }
        yield return Row("Configuration", $"{c.Value}, attributes {c.Attributes:X2}h, max power field {c.MaxPowerUnits}", config);
        foreach (var i in c.Interfaces)
        {
            yield return Row($"Interface {i.Number}, alternate {i.Alternate}",
                $"{ClassCodes.Name(i.Class)} ({i.Class:X2}h/{i.SubClass:X2}h/{i.Protocol:X2}h)", config);
            foreach (var e in i.Endpoints)
                yield return Row($"  Endpoint {e.Address:X2}h",
                    $"{(e.IsIn ? "In" : "Out")}, {e.TransferType}, {e.MaxPacketSize & 0x7FF} bytes, interval {e.Interval}", config);
        }
    }
}

public sealed class TopologyViewModel : PageViewModel
{
    private readonly TopologyService _topology;
    private readonly DeviceInventoryService _inventory;
    private readonly DeviceSelection _selection;
    private TreeItem? _selected;

    public TopologyViewModel(TopologyService topology, DeviceInventoryService inventory, DeviceSelection selection,
        INavigator navigator, IUserInterface ui)
        : base(PageId.Topology, "USB topology", "\uE968")
    {
        (_topology, _inventory, _selection) = (topology, inventory, selection);
        RefreshCommand = new AsyncCommand(LoadAsync, e => ui.Notify(Severity.Critical, Title, e.Message));
        InspectCommand = new Command(() =>
        {
            if (_selected?.Node.InstanceId != null) navigator.NavigateTo(PageId.Inspector);
        });
        ExpandCommand = new Command(() => Expand(Roots, true));
        CollapseCommand = new Command(() => Expand(Roots, false));
    }

    public ICommand RefreshCommand { get; }
    public ICommand InspectCommand { get; }
    public ICommand ExpandCommand { get; }
    public ICommand CollapseCommand { get; }
    public IReadOnlyList<TreeItem> Roots { get; private set; } = [];
    public IReadOnlyList<PropertyRow> SelectedProperties { get; private set; } = [];

    public TreeItem? Selected
    {
        get => _selected;
        set
        {
            _selected = value;
            if (value?.Node.InstanceId is { } id)
                _selection.Selected = new DeviceIdentity(Find(id)?.Device.Identity.MachineId ?? "local", id);
            var rows = new List<PropertyRow>();
            if (value?.Node.InstanceId is { } instance) rows.Add(new("Instance ID", instance, "Windows PnP", "Direct"));
            if (value?.Node.Error is { } error) rows.Add(new("Unavailable", error, "Hub query", "Failed"));
            rows.AddRange(DescriptorText.Port(value?.Node.Port));
            SelectedProperties = rows;
            Raise();
            Raise(nameof(SelectedProperties));
        }
    }

    public override async Task LoadAsync()
    {
        IsBusy = true;
        try
        {
            await _inventory.RefreshAsync();
            var nodes = await _topology.RefreshAsync();
            Selected = null;
            Roots = nodes.Select(Item).ToList();
            Raise(nameof(Roots));
        }
        finally { IsBusy = false; }
    }

    private DeviceRecord? Find(string instanceId) => _inventory.Current.FirstOrDefault(r =>
        r.Device.Identity.InstanceId.Equals(instanceId, StringComparison.OrdinalIgnoreCase));

    private TreeItem Item(TopologyNode node)
    {
        var name = node.Name ?? (node.InstanceId is { } id ? Find(id)?.Name ?? id : node.Kind switch
        {
            NodeKind.Unattached => "Hubs with an unknown position",
            NodeKind.Port => "Empty",
            _ => "Unidentified device",
        });
        var port = node.Port;
        return new TreeItem
        {
            Label = port is null ? name : $"Port {port.Number}: {name}",
            Detail = port is null || port.Status == PortStatus.NoDevice ? ""
                : port.Status == PortStatus.Connected ? Descriptors.SpeedName(port.Speed) : port.Status.ToString(),
            Node = node,
            Children = node.Children.Select(Item).ToList(),
        };
    }

    private static void Expand(IEnumerable<TreeItem> items, bool open)
    {
        foreach (var item in items)
        {
            item.IsExpanded = open;
            Expand(item.Children, open);
        }
    }
}

public sealed class InspectorViewModel : PageViewModel
{
    private readonly DeviceInventoryService _inventory;
    private readonly TopologyService _topology;
    private readonly DeviceSelection _selection;
    private readonly IVolumeSource _volumes;

    public InspectorViewModel(DeviceInventoryService inventory, TopologyService topology, DeviceSelection selection,
        IVolumeSource volumes, IUserInterface ui)
        : base(PageId.Inspector, "Inspector", "\uE721")
    {
        (_inventory, _topology, _selection) = (inventory, topology, selection);
        _volumes = volumes;
        RefreshCommand = new AsyncCommand(LoadAsync, e => ui.Notify(Severity.Critical, Title, e.Message));
    }

    public ICommand RefreshCommand { get; }
    public string Heading { get; private set; } = "No device selected";
    public IReadOnlyList<PropertyRow> Properties { get; private set; } = [];

    public override async Task LoadAsync()
    {
        var id = _selection.Selected?.InstanceId;
        if (id is null)
        {
            Heading = "No device selected. Choose one under Devices or USB topology.";
            Properties = [];
        }
        else
        {
            await _inventory.RefreshAsync();
            await _topology.RefreshAsync();
            var record = _inventory.Current.FirstOrDefault(r =>
                r.Device.Identity.InstanceId.Equals(id, StringComparison.OrdinalIgnoreCase));
            Heading = record?.Name ?? id;
            var rows = record is null ? [] : DeviceText.Properties(record).ToList();
            rows.AddRange(DescriptorText.Port(_topology.Find(id)?.Port));
            foreach (var v in (await Task.Run(_volumes.Volumes))
                         .Where(v => v.DeviceChain.Contains(id, StringComparer.OrdinalIgnoreCase)))
            {
                rows.Add(new($"Volume {v.Root}", $"{v.Label} {v.FileSystem} {v.VolumeId}",
                    "Volume and disk queries", "Derived from the disk's parent devices"));
                if (v.DiskNumber is { } disk)
                    rows.Add(new("Disk number now", disk.ToString(), "IOCTL_STORAGE_GET_DEVICE_NUMBER",
                        "Changes between connections"));
            }
            Properties = rows;
        }
        Raise(nameof(Heading));
        Raise(nameof(Properties));
    }
}
