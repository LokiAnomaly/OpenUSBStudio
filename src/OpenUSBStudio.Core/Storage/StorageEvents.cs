// SPDX-License-Identifier: GPL-3.0-or-later
using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using OpenUSBStudio.Core.Identity;
using OpenUSBStudio.Core.Models;

namespace OpenUSBStudio.Core.Storage;

public static class StorageChannels
{
    public const string Partition = "Microsoft-Windows-Partition/Diagnostic";
    public const string Storsvc = "Microsoft-Windows-Storsvc/Diagnostic";

    /// <summary>Only the channel and event ID pairs the research established.</summary>
    public static readonly IReadOnlyList<(string Channel, int[] EventIds)> All =
        [(Partition, [1001, 1006]), (Storsvc, [1001])];

    public static string Query(IEnumerable<int> ids) =>
        $"*[System[({string.Join(" or ", ids.Select(i => $"EventID={i}"))})]]";
}

public static class StorageEventParser
{
    private static readonly XNamespace Ns = "http://schemas.microsoft.com/win/2004/08/events/event";

    /// <summary>
    /// Null if the XML is not one of the known events. Fields are found by name, and a missing one stays null.
    /// Which of them Partition 1001 and 1006 each carry is not established, so none is required.
    /// </summary>
    public static StorageEvent? Parse(string xml, string machineId, DateTimeOffset collectedUtc)
    {
        XElement? root;
        try { root = XDocument.Parse(xml).Root; }
        catch (XmlException) { return null; }
        var system = root?.Element(Ns + "System");
        var channel = system?.Element(Ns + "Channel")?.Value;
        if (channel is null
            || !int.TryParse(system!.Element(Ns + "EventID")?.Value, out var eventId)
            || !long.TryParse(system.Element(Ns + "EventRecordID")?.Value, out var recordId)
            || !DateTimeOffset.TryParse(system.Element(Ns + "TimeCreated")?.Attribute("SystemTime")?.Value,
                CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var time)
            || !StorageChannels.All.Any(c => c.Channel == channel && c.EventIds.Contains(eventId)))
            return null;

        var data = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var item in root!.Element(Ns + "EventData")?.Elements(Ns + "Data") ?? [])
            if (item.Attribute("Name")?.Value is { } name && item.Value.Trim() is { Length: > 0 } value
                && value != "NULL") // written by Windows where a disk reports nothing
                data[name] = value;

        var partition = channel == StorageChannels.Partition;
        string? Text(string name) => data.GetValueOrDefault(name);
        long? Number(string name) =>
            long.TryParse(Text(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : null;
        int? Small(string name) => Number(name) is { } n and >= int.MinValue and <= int.MaxValue ? (int)n : null;

        return new StorageEvent(machineId, channel, eventId, recordId, time.ToUniversalTime(), collectedUtc, xml,
            Small("DiskNumber"),
            Text(partition ? "Manufacturer" : "VendorId"),
            Text(partition ? "Model" : "ProductId"),
            Text(partition ? "Revision" : "ProductRevision"),
            Text("SerialNumber"), Text("ParentId"),
            Number(partition ? "Capacity" : "Size"),
            Small("BusType"), Text("FileSystem"));
    }

    public static string? Computer(string xml)
    {
        try { return XDocument.Parse(xml).Root?.Element(Ns + "System")?.Element(Ns + "Computer")?.Value; }
        catch (XmlException) { return null; }
    }

    /// <summary>BusType 7 is USB. Without a bus type, a USB parent ID decides.</summary>
    public static bool IsUsb(StorageEvent e) => e.BusType is { } bus
        ? bus == 7
        : e.ParentId?.StartsWith("USB", StringComparison.OrdinalIgnoreCase) == true;
}

public static class StorageCorrelator
{
    /// <summary>The known instance an event belongs to, and why. Null when nothing establishes it.</summary>
    public static (DeviceIdentity Device, string Basis)? Match(StorageEvent item, IReadOnlyList<UsbDevice> devices)
    {
        // An event read from another computer's log says nothing about instances on this one.
        var local = devices.Where(d => d.Identity.MachineId.Equals(item.MachineId, StringComparison.OrdinalIgnoreCase))
            .ToList();
        var parent = local.FirstOrDefault(d =>
            d.Identity.InstanceId.Equals(item.ParentId, StringComparison.OrdinalIgnoreCase));
        if (parent != null) return (parent.Identity, "Parent ID (high confidence)");

        var serial = item.SerialNumber;
        if (string.IsNullOrEmpty(serial)) return null;
        var matches = local.Where(d => serial.Equals(d.SerialNumber, StringComparison.OrdinalIgnoreCase)).Take(2).ToList();
        return matches.Count switch
        {
            0 => null,
            1 => (matches[0].Identity, "Serial number (medium confidence)"),
            _ => (matches[0].Identity, "Serial number shared by several instances (low confidence)"),
        };
    }
}
