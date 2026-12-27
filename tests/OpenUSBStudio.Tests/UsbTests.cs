// SPDX-License-Identifier: GPL-3.0-or-later
using OpenUSBStudio.Core.Usb;
using Xunit;

namespace OpenUSBStudio.Tests;

public class UsbTests
{
    // Synthetic descriptors laid out as in usbioctl.h (packed) and the USB specification.
    private static byte[] Connection(byte speed, uint status)
    {
        var d = new byte[35];
        d[0] = 3;
        byte[] device = [18, 1, 0x00, 0x02, 0, 0, 0, 64, 0x34, 0x12, 0xCD, 0xAB, 0x00, 0x01, 1, 2, 3, 1];
        device.CopyTo(d, 4);
        d[23] = speed;
        d[31] = (byte)status;
        return d;
    }

    [Fact]
    public void Reads_port_connection_information()
    {
        var port = Descriptors.Connection(Connection(2, 1))!;
        Assert.Equal(3, port.Number);
        Assert.Equal(PortStatus.Connected, port.Status);
        Assert.Equal(UsbSpeed.High, port.Speed);
        Assert.Equal((ushort)0x1234, port.Device!.Vid);
        Assert.Equal((ushort)0xABCD, port.Device.Pid);
        Assert.Null(Descriptors.Connection(new byte[34]));
    }

    [Fact]
    public void An_empty_port_keeps_the_number_that_was_asked_about()
    {
        var answer = new byte[35]; // no device, and index 0, as seen on an xHCI root hub
        var port = Descriptors.ForPort(Descriptors.Connection(answer)!, 7);
        Assert.Equal(7, port.Number);
        Assert.Equal(PortStatus.NoDevice, port.Status);
    }

    [Fact]
    public void SuperSpeed_comes_from_the_v2_flags()
    {
        var v2 = new byte[16];
        v2[12] = 3; // operating and capable
        var port = Descriptors.ApplySpeedFlags(Descriptors.Connection(Connection(2, 1))!, v2);
        Assert.Equal(UsbSpeed.Super, port.Speed);
        Assert.True(port.SuperSpeedCapable);
    }

    [Fact]
    public void Reads_interfaces_and_endpoints_and_stops_on_a_bad_length()
    {
        byte[] data =
        [
            9, 2, 34, 0, 1, 1, 0, 0x80, 50,
            9, 4, 0, 0, 2, 8, 6, 0x50, 0,
            7, 5, 0x81, 2, 0x00, 0x02, 0,
            7, 5, 0x02, 2, 0x00, 0x02, 0,
            0, 5,
        ];
        var configuration = Descriptors.Configuration(data)!;
        var only = Assert.Single(configuration.Interfaces);
        Assert.Equal((byte)8, only.Class);
        Assert.Equal(2, only.Endpoints.Count);
        Assert.True(only.Endpoints[0].IsIn);
        Assert.Equal("Bulk", only.Endpoints[0].TransferType);
        Assert.Equal((ushort)512, only.Endpoints[1].MaxPacketSize);
    }

    [Fact]
    public void Builds_the_tree_and_keeps_unplaced_hubs_apart()
    {
        var port = new PortData(1, PortStatus.Connected, IsHub: true, DriverKey: "hubkey");
        var stick = new PortData(1, PortStatus.Connected, DriverKey: "stickkey");
        var bus = new BusData(
            [new("PCI\\HC")],
            [
                new("USB\\ROOT", "PCI\\HC", null, [port, new(2, PortStatus.NoDevice)]),
                new("USB\\HUB", "USB\\ROOT", "hubkey", [stick]),
                new("USB\\LOST", null, null, []),
            ],
            new Dictionary<string, string> { ["hubkey"] = "USB\\HUB", ["stickkey"] = "USB\\STICK" });

        var roots = TopologyBuilder.Build(bus);

        Assert.Equal(2, roots.Count);
        var hub = roots[0].Children[0].Children[0];
        Assert.Equal("USB\\HUB", hub.InstanceId);
        Assert.Equal("USB\\STICK", Assert.Single(hub.Children).InstanceId);
        Assert.Equal(NodeKind.Unattached, roots[1].Kind);
        Assert.Equal("USB\\LOST", Assert.Single(roots[1].Children).InstanceId);
    }
}
