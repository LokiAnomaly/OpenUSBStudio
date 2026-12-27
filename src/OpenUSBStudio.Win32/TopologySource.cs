// SPDX-License-Identifier: GPL-3.0-or-later
using System.Buffers.Binary;
using System.ComponentModel;
using System.Text;
using Microsoft.Win32.SafeHandles;
using OpenUSBStudio.Core.Evidence;
using OpenUSBStudio.Core.Platform;
using OpenUSBStudio.Core.Usb;
using OpenUSBStudio.Win32.Native;

namespace OpenUSBStudio.Win32;

/// <summary>Hub queries as made by Microsoft's USBView sample. All of them only read.</summary>
public sealed class TopologySource : ITopologySource
{
    private static readonly Guid HostController = new("3ABF6F2D-71C4-462A-8A92-1E6861E6AF27");
    private static readonly Guid Hub = new("F18A0E88-C30C-11D0-8815-00A0C906BED8");

    private const uint NodeInformation = 0x220408;
    private const uint DescriptorFromConnection = 0x220410;
    private const uint DriverKeyName = 0x220420;
    private const uint ConnectionInformationEx = 0x220448;
    private const uint ConnectionInformationExV2 = 0x22045C;

    public BusData Read(CancellationToken ct)
    {
        var devices = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var node in SetupApi.DevNodes("USB", presentOnly: true))
            if (DriverKey(node) is { } key && CfgMgr.InstanceId(node) is { } id)
                devices[key] = id;

        var controllers = new List<ControllerData>();
        foreach (var (_, node) in SetupApi.Interfaces(HostController))
            if (CfgMgr.InstanceId(node) is { } id)
                controllers.Add(new(id, Text(node, PropertyNames.FriendlyName)
                    ?? Text(node, PropertyNames.DeviceDescription)));

        var hubs = new List<HubData>();
        foreach (var (path, node) in SetupApi.Interfaces(Hub))
        {
            ct.ThrowIfCancellationRequested();
            if (CfgMgr.InstanceId(node) is not { } id) continue;
            var parent = CfgMgr.CM_Get_Parent(out var up, node, 0) == CfgMgr.Success ? CfgMgr.InstanceId(up) : null;
            var (ports, error) = ReadHub(path, ct);
            hubs.Add(new(id, parent, DriverKey(node), ports, error));
        }
        return new(controllers, hubs, devices);
    }

    private static string? Text(uint node, string name)
    {
        var property = DeviceProperties.All.First(p => p.Name == name);
        return CfgMgr.Property(node, name, property.Key, property.KeyName).Value;
    }

    private static string? DriverKey(uint node) =>
        CfgMgr.Property(node, PropertyNames.DriverKey, DeviceProperties.DriverKey, "DEVPKEY_Device_Driver").Value;

    private static (IReadOnlyList<PortData>, string?) ReadHub(string path, CancellationToken ct)
    {
        using var hub = Kernel.Open(path, Kernel.GenericWrite);
        if (hub is null) return ([], "The hub could not be opened.");
        var information = Kernel.Ioctl(hub, NodeInformation, new byte[76], out var error);
        if (information is null || Descriptors.HubPortCount(information) is not { } count)
            return ([], $"Hub information: {new Win32Exception(error).Message}");

        var ports = new List<PortData>();
        for (var number = 1; number <= count; number++)
        {
            ct.ThrowIfCancellationRequested();
            ports.Add(ReadPort(hub, number));
        }
        return (ports, null);
    }

    private static PortData ReadPort(SafeFileHandle hub, int number)
    {
        // Room for the fixed part and 30 open pipes.
        var request = Request(number, 35 + 30 * 11);
        var answer = Kernel.Ioctl(hub, ConnectionInformationEx, request, out var error);
        if (answer is null || Descriptors.Connection(answer) is not { } port)
            return new(number, PortStatus.Unknown, Error: new Win32Exception(error).Message);
        port = Descriptors.ForPort(port, number);

        var v2 = Request(number, 16);
        BinaryPrimitives.WriteUInt32LittleEndian(v2.AsSpan(4), 16); // Length
        BinaryPrimitives.WriteUInt32LittleEndian(v2.AsSpan(8), 4);  // the caller understands USB 3.00
        if (Kernel.Ioctl(hub, ConnectionInformationExV2, v2, out _) is { } flags)
            port = Descriptors.ApplySpeedFlags(port, flags);

        if (port.Status == PortStatus.NoDevice) return port;
        return port with { DriverKey = ReadDriverKey(hub, number), Configuration = ReadConfiguration(hub, number) };
    }

    private static string? ReadDriverKey(SafeFileHandle hub, int number)
    {
        var answer = Kernel.Ioctl(hub, DriverKeyName, Request(number, 1032), out _);
        if (answer is null || answer.Length <= 8) return null;
        var name = Encoding.Unicode.GetString(answer, 8, (answer.Length - 8) & ~1);
        var end = name.IndexOf('\0');
        return end >= 0 ? name[..end] : name;
    }

    private static Configuration? ReadConfiguration(SafeFileHandle hub, int number)
    {
        byte[]? Get(int length)
        {
            // USB_DESCRIPTOR_REQUEST: port, then an 8-byte setup packet, then room for the data.
            var request = Request(number, 12 + length);
            request[4] = 0x80;
            request[5] = 6; // GET_DESCRIPTOR
            BinaryPrimitives.WriteUInt16LittleEndian(request.AsSpan(6), 2 << 8); // configuration 0
            BinaryPrimitives.WriteUInt16LittleEndian(request.AsSpan(10), (ushort)length);
            var answer = Kernel.Ioctl(hub, DescriptorFromConnection, request, out _);
            return answer is { Length: > 12 } ? answer[12..] : null;
        }

        var head = Get(9);
        if (head is not { Length: >= 4 }) return null;
        var total = BinaryPrimitives.ReadUInt16LittleEndian(head.AsSpan(2));
        return total >= 9 && Get(total) is { } all ? Descriptors.Configuration(all) : null;
    }

    private static byte[] Request(int port, int size)
    {
        var buffer = new byte[size];
        BinaryPrimitives.WriteInt32LittleEndian(buffer, port);
        return buffer;
    }
}
