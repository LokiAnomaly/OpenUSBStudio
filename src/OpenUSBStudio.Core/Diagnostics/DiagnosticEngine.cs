// SPDX-License-Identifier: GPL-3.0-or-later
using OpenUSBStudio.Core.Evidence;
using OpenUSBStudio.Core.Identity;
using OpenUSBStudio.Core.Models;
using OpenUSBStudio.Core.Usb;

namespace OpenUSBStudio.Core.Diagnostics;

public sealed record DeviceFacts(UsbDevice Device, int? ProblemCode, string? Parent, DateTimeOffset ObservedUtc,
    IReadOnlyList<PropertyEvidence> Latest, PortData? Port = null);

/// <summary>Rules over recorded observations. None of them concludes that a device is defective.</summary>
public static class DiagnosticEngine
{
    public const int ReconnectCount = 3;
    public static readonly TimeSpan ReconnectWindow = TimeSpan.FromMinutes(5);

    public static IReadOnlyList<DiagnosticFinding> Run(IEnumerable<DeviceFacts> devices,
        IEnumerable<DeviceEvent> events)
    {
        var found = new List<DiagnosticFinding>();
        foreach (var facts in devices) Check(facts, found);

        foreach (var group in events.Where(e => e.Type == DeviceEventType.Removed).GroupBy(e => e.Identity))
        {
            var times = group.Select(e => e.OccurredUtc).Order().ToList();
            for (var i = times.Count - 1; i >= ReconnectCount - 1; i--)
            {
                if (times[i] - times[i - ReconnectCount + 1] > ReconnectWindow) continue;
                found.Add(new("REPEATED_RECONNECT", group.Key,
                    $"At least {ReconnectCount} removals within {ReconnectWindow.TotalMinutes:0} minutes.",
                    "Device notifications recorded by this application", times[i], Confidence.High,
                    "Windows removed the device interface repeatedly while monitoring was running.",
                    "Not why: unplugging by hand, power saving, a cable, a hub or the device all look the same."));
                break;
            }
        }
        return found;
    }

    private static void Check(DeviceFacts f, List<DiagnosticFinding> found)
    {
        if (f.Device.IsConnected != true) return; // state of an absent device is stale or unknown

        void Add(string code, string observed, string source, string does, string doesNot,
            Confidence confidence = Confidence.High) =>
            found.Add(new(code, f.Device.Identity, observed, source, f.ObservedUtc, confidence, does, doesNot));

        const string problemSource = "DEVPKEY_Device_ProblemCode";
        if (f.ProblemCode == 22)
            Add("DISABLED", "Problem code 22.", problemSource, "Windows has the device disabled.",
                "Not who disabled it or that anything is wrong with it.");
        else if (f.ProblemCode == 28)
            Add("MISSING_DRIVER", "Problem code 28.", problemSource, "No driver is installed for this instance.",
                "Not that the hardware is faulty.");
        else if (f.ProblemCode is > 0)
            Add("DEVICE_PROBLEM", $"Problem code {f.ProblemCode}.", problemSource,
                "Windows reports a problem with this instance.", "The code alone does not identify the cause.");

        if (InstanceId.TryParse(f.Device.Identity.InstanceId)?.Vid == 0)
            Add("ENUMERATION_FAILED", "Vendor ID 0000.", "Instance ID",
                "Windows created a placeholder because it could not identify what is on the port.",
                "Not which device it is or why identification failed.");

        if (f.Port is { SuperSpeedCapable: true, Speed: < UsbSpeed.Super } port)
            Add("REDUCED_SPEED", $"SuperSpeed capable, operating at {Descriptors.SpeedName(port.Speed)}.",
                "IOCTL_USB_GET_NODE_CONNECTION_INFORMATION_EX_V2",
                "The connection is slower than the device supports.",
                "Not whether the port, hub, cable or device is the limit.", Confidence.Medium);

        if (f.Parent is null)
            Add("PARENT_MISSING", "No parent reported.", "DEVPKEY_Device_Parent",
                "The place of this device in the tree is unknown.", "Not that the device has no parent.",
                Confidence.Medium);

        var failed = f.Latest.Where(p => p.Status is ReadStatus.Failed or ReadStatus.AccessDenied)
            .Select(p => p.Name).ToList();
        if (failed.Count > 0)
            Add("PROPERTY_READ_FAILED", "Could not read: " + string.Join(", ", failed), "Configuration Manager",
                "Some information is missing from what is shown.", "Not that the device is defective.",
                Confidence.Low);
    }

    public static DiagnosticFinding? PortFailure(PortData port, string hubId, DateTimeOffset at) =>
        port.Status is PortStatus.NoDevice or PortStatus.Connected or PortStatus.Unknown ? null
            : new("PORT_STATUS", null, $"Port {port.Number} of {hubId}: {port.Status}.",
                "IOCTL_USB_GET_NODE_CONNECTION_INFORMATION_EX", at, Confidence.High,
                "The hub reported this state for the port at that moment.",
                "Not which part caused it, or that it persists.");
}
