// SPDX-License-Identifier: GPL-3.0-or-later
namespace OpenUSBStudio.Core.Usb;

public sealed record ControllerData(string InstanceId, string? Name = null);

/// <param name="Ports">Empty when <paramref name="Error"/> says why the hub could not be queried.</param>
public sealed record HubData(string InstanceId, string? ParentId, string? DriverKey, IReadOnlyList<PortData> Ports,
    string? Error = null);

/// <param name="Devices">Present device instance IDs by driver key.</param>
public sealed record BusData(IReadOnlyList<ControllerData> Controllers, IReadOnlyList<HubData> Hubs,
    IReadOnlyDictionary<string, string> Devices);

public enum NodeKind { Controller, Hub, Device, Port, Unattached }

public sealed record TopologyNode(NodeKind Kind, string? InstanceId, PortData? Port, string? Error,
    IReadOnlyList<TopologyNode> Children, string? Name = null);

public static class TopologyBuilder
{
    public static IReadOnlyList<TopologyNode> Build(BusData bus)
    {
        var placed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool Same(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        TopologyNode Hub(HubData hub, PortData? at) =>
            new(NodeKind.Hub, hub.InstanceId, at, hub.Error, hub.Ports.Select(Port).ToList());

        TopologyNode Port(PortData port)
        {
            if (port.Status == PortStatus.NoDevice) return new(NodeKind.Port, null, port, null, []);
            // The port is tied to a device node only through the driver key. Without one it stays unnamed.
            var id = port.DriverKey != null ? bus.Devices.GetValueOrDefault(port.DriverKey) : null;
            var child = port.IsHub
                ? bus.Hubs.FirstOrDefault(h => Same(h.InstanceId, id)
                    || (port.DriverKey != null && Same(h.DriverKey, port.DriverKey)))
                : null;
            if (child != null && placed.Add(child.InstanceId)) return Hub(child, port);
            return new(port.IsHub ? NodeKind.Hub : NodeKind.Device, id, port, port.Error, []);
        }

        var roots = new List<TopologyNode>();
        foreach (var controller in bus.Controllers)
        {
            var hubs = bus.Hubs.Where(h => Same(h.ParentId, controller.InstanceId) && placed.Add(h.InstanceId))
                .ToList();
            roots.Add(new(NodeKind.Controller, controller.InstanceId, null, null,
                hubs.Select(h => Hub(h, null)).ToList(), controller.Name));
        }

        // Hubs whose place could not be established are shown apart, not guessed into the tree.
        var orphans = new List<TopologyNode>();
        foreach (var hub in bus.Hubs)
            if (placed.Add(hub.InstanceId)) orphans.Add(Hub(hub, null));
        orphans.RemoveAll(o => roots.SelectMany(Flatten).Any(n => Same(n.InstanceId, o.InstanceId)));
        if (orphans.Count > 0) roots.Add(new(NodeKind.Unattached, null, null, null, orphans));
        return roots;
    }

    public static IEnumerable<TopologyNode> Flatten(TopologyNode node) =>
        node.Children.SelectMany(Flatten).Prepend(node);
}
