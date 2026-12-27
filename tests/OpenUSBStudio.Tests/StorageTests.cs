// SPDX-License-Identifier: GPL-3.0-or-later
using OpenUSBStudio.Core.Identity;
using OpenUSBStudio.Core.Models;
using OpenUSBStudio.Core.Storage;
using Xunit;

namespace OpenUSBStudio.Tests;

public class StorageTests
{
    // Synthetic event XML. It follows the field names in the research, not a capture from a real computer.
    private static string Xml(string channel, int id, string data) => $"""
        <Event xmlns="http://schemas.microsoft.com/win/2004/08/events/event">
          <System><EventID>{id}</EventID><TimeCreated SystemTime="2026-01-02T03:04:05.000Z"/>
          <EventRecordID>42</EventRecordID><Channel>{channel}</Channel><Computer>PC</Computer></System>
          <EventData>{data}</EventData>
        </Event>
        """;

    private static StorageEvent? Parse(string xml) => StorageEventParser.Parse(xml, "test-pc", DateTimeOffset.UtcNow);

    [Fact]
    public void Storsvc_and_partition_fields_map_to_the_same_columns()
    {
        var storsvc = Parse(Xml(StorageChannels.Storsvc, 1001,
            "<Data Name=\"VendorId\">ACME </Data><Data Name=\"Size\">1000</Data><Data Name=\"BusType\">7</Data>"))!;
        var partition = Parse(Xml(StorageChannels.Partition, 1006,
            "<Data Name=\"Manufacturer\">ACME</Data><Data Name=\"Capacity\">1000</Data>"))!;
        Assert.Equal("ACME", storsvc.Vendor);
        Assert.Equal("ACME", partition.Vendor);
        Assert.Equal(1000L, storsvc.CapacityBytes);
        Assert.Equal(1000L, partition.CapacityBytes);
        Assert.Null(partition.SerialNumber);
        Assert.True(StorageEventParser.IsUsb(storsvc));
        Assert.False(StorageEventParser.IsUsb(partition));
    }

    // Values as captured on real hardware.
    [Fact]
    public void The_NULL_placeholder_and_padding_are_not_values()
    {
        var disk = Parse(Xml(StorageChannels.Partition, 1006,
            "<Data Name=\"Manufacturer\">NULL</Data><Data Name=\"Model\">CT2000MX500SSD1</Data>"))!;
        var stick = Parse(Xml(StorageChannels.Storsvc, 1001,
            "<Data Name=\"VendorId\">General </Data><Data Name=\"ProductId\">UDisk           </Data>"))!;
        Assert.Null(disk.Vendor);
        Assert.Equal("CT2000MX500SSD1", disk.Product);
        Assert.Equal("General", stick.Vendor);
        Assert.Equal("UDisk", stick.Product);
    }

    [Theory]
    [InlineData("Microsoft-Windows-Storsvc/Diagnostic", 1006)]
    [InlineData("Application", 1001)]
    public void Other_events_are_refused(string channel, int id) => Assert.Null(Parse(Xml(channel, id, "")));

    [Fact]
    public void Malformed_xml_is_refused() => Assert.Null(Parse("<Event"));

    [Fact]
    public void Matching_prefers_the_parent_id_and_ignores_other_computers()
    {
        var device = new UsbDevice
        {
            Identity = new DeviceIdentity("test-pc", @"USB\VID_1234&PID_ABCD\SN1"), SerialNumber = "SN1",
        };
        var item = Parse(Xml(StorageChannels.Storsvc, 1001,
            "<Data Name=\"ParentId\">USB\\VID_1234&amp;PID_ABCD\\SN1</Data><Data Name=\"SerialNumber\">SN1</Data>"))!;
        Assert.StartsWith("Parent ID", StorageCorrelator.Match(item, [device])!.Value.Basis);
        Assert.StartsWith("Serial", StorageCorrelator.Match(item with { ParentId = null }, [device])!.Value.Basis);
        Assert.Null(StorageCorrelator.Match(item with { MachineId = "file:OTHER" }, [device]));
    }

    [Fact]
    public void Query_filters_by_event_id() =>
        Assert.Equal("*[System[(EventID=1001 or EventID=1006)]]", StorageChannels.Query([1001, 1006]));
}
