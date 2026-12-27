// SPDX-License-Identifier: GPL-3.0-or-later
using System.Buffers.Binary;

namespace OpenUSBStudio.Core.Usb;

public enum PortStatus
{
    NoDevice, Connected, FailedEnumeration, GeneralFailure, Overcurrent, NotEnoughPower, NotEnoughBandwidth,
    HubNestedTooDeeply, InLegacyHub, Enumerating, Resetting, Unknown,
}

public enum UsbSpeed { Low, Full, High, Super, SuperPlus }

public sealed record DeviceDescriptor(ushort UsbVersion, byte Class, byte SubClass, byte Protocol, byte MaxPacketSize0,
    ushort Vid, ushort Pid, ushort DeviceVersion, byte Configurations);

public sealed record Endpoint(byte Address, byte Attributes, ushort MaxPacketSize, byte Interval)
{
    public bool IsIn => (Address & 0x80) != 0;
    public string TransferType => (Attributes & 3) switch { 0 => "Control", 1 => "Isochronous", 2 => "Bulk", _ => "Interrupt" };
}

public sealed record UsbInterface(byte Number, byte Alternate, byte Class, byte SubClass, byte Protocol,
    IReadOnlyList<Endpoint> Endpoints);

public sealed record Configuration(byte Value, byte Attributes, int MaxPowerUnits, IReadOnlyList<UsbInterface> Interfaces);

/// <summary>What a hub reported about one of its ports.</summary>
public sealed record PortData(int Number, PortStatus Status, UsbSpeed? Speed = null, bool IsHub = false,
    bool? SuperSpeedCapable = null, string? DriverKey = null, DeviceDescriptor? Device = null,
    Configuration? Configuration = null, string? Error = null);

/// <summary>
/// Parsers for the packed structures in usbioctl.h and usbspec.h. All input comes from devices, so every
/// length is checked and short data gives null.
/// </summary>
public static class Descriptors
{
    private static ushort U16(ReadOnlySpan<byte> data, int at) => BinaryPrimitives.ReadUInt16LittleEndian(data[at..]);
    private static uint U32(ReadOnlySpan<byte> data, int at) => BinaryPrimitives.ReadUInt32LittleEndian(data[at..]);

    /// <summary>USB_NODE_INFORMATION for a hub: bNumberOfPorts.</summary>
    public static int? HubPortCount(ReadOnlySpan<byte> nodeInformation) =>
        nodeInformation.Length >= 7 && U32(nodeInformation, 0) == 0 ? nodeInformation[6] : null;

    public static DeviceDescriptor? Device(ReadOnlySpan<byte> d) =>
        d.Length >= 18 && d[0] >= 18 && d[1] == 1
            ? new(U16(d, 2), d[4], d[5], d[6], d[7], U16(d, 8), U16(d, 10), U16(d, 12), d[17])
            : null;

    /// <summary>USB_NODE_CONNECTION_INFORMATION_EX.</summary>
    public static PortData? Connection(ReadOnlySpan<byte> d)
    {
        if (d.Length < 35) return null;
        var number = (int)U32(d, 0);
        var raw = U32(d, 31);
        var status = raw < (uint)PortStatus.Unknown ? (PortStatus)raw : PortStatus.Unknown;
        if (status == PortStatus.NoDevice) return new(number, status);
        UsbSpeed? speed = d[23] <= 3 ? (UsbSpeed)d[23] : null;
        return new(number, status, speed, IsHub: d[24] != 0, Device: Device(d[4..22]));
    }

    /// <summary>
    /// The number is the one that was asked about. Hubs can answer with index 0 for an empty port.
    /// </summary>
    public static PortData ForPort(PortData answer, int asked) => answer with { Number = asked };

    /// <summary>
    /// USB_NODE_CONNECTION_INFORMATION_EX_V2 flags. The speed field of the older structure does not
    /// show SuperSpeed on its own.
    /// </summary>
    public static PortData ApplySpeedFlags(PortData port, ReadOnlySpan<byte> v2)
    {
        if (v2.Length < 16) return port;
        var flags = U32(v2, 12);
        return port with
        {
            Speed = (flags & 4) != 0 ? UsbSpeed.SuperPlus : (flags & 1) != 0 ? UsbSpeed.Super : port.Speed,
            SuperSpeedCapable = (flags & 2) != 0,
        };
    }

    /// <summary>A configuration descriptor and the interface and endpoint descriptors after it.</summary>
    public static Configuration? Configuration(ReadOnlySpan<byte> d)
    {
        if (d.Length < 9 || d[0] < 9 || d[1] != 2) return null;
        var interfaces = new List<UsbInterface>();
        List<Endpoint>? endpoints = null;
        var end = Math.Min(d.Length, U16(d, 2));
        for (var at = (int)d[0]; at + 2 <= end; at += d[at])
        {
            var length = d[at];
            if (length < 2 || at + length > end) break;
            if (d[at + 1] == 4 && length >= 9)
                interfaces.Add(new(d[at + 2], d[at + 3], d[at + 5], d[at + 6], d[at + 7], endpoints = []));
            else if (d[at + 1] == 5 && length >= 7)
                endpoints?.Add(new(d[at + 2], d[at + 3], U16(d, at + 4), d[at + 6]));
        }
        return new(d[5], d[7], d[8], interfaces);
    }

    public static string SpeedName(UsbSpeed? speed) => speed switch
    {
        UsbSpeed.Low => "Low (1.5 Mb/s)",
        UsbSpeed.Full => "Full (12 Mb/s)",
        UsbSpeed.High => "High (480 Mb/s)",
        UsbSpeed.Super => "SuperSpeed (5 Gb/s or higher)",
        UsbSpeed.SuperPlus => "SuperSpeedPlus (10 Gb/s or higher)",
        _ => "Unknown",
    };
}
