// SPDX-License-Identifier: GPL-3.0-or-later
using OpenUSBStudio.Core.Evidence;
using OpenUSBStudio.Services;
using OpenUSBStudio.UsbIds;
using Xunit;

namespace OpenUSBStudio.Tests;

public class InventoryTests
{
    private const string Stick = @"USB\VID_1D6B&PID_0002\SERIAL01";

    private static DeviceInventoryService Create(FakeDevices devices, FakeObservations store) =>
        new(devices, store, new FakeCorrelations(), UsbIdDatabase.Load());

    [Fact]
    public async Task Adds_names_and_class_as_derived_values()
    {
        var devices = new FakeDevices();
        devices.Items.Add(FakeDevices.Observation(Stick, true,
            (PropertyNames.CompatibleIds, "USB\\Class_08&SubClass_06&Prot_50\nUSB\\Class_08")));
        var record = Assert.Single(await Create(devices, new FakeObservations()).RefreshAsync());

        Assert.Equal("Linux Foundation", record.Device.VendorName);
        Assert.Equal((byte)8, record.Device.Class);
        Assert.Equal((byte)0x50, record.Device.Protocol);
        Assert.Equal(ValueOrigin.Derived, record.Projection.Provenance[PropertyNames.VendorName].Evidence.Origin);
        Assert.True(record.Device.IsConnected);
    }

    [Fact]
    public async Task Unchanged_devices_are_stored_once()
    {
        var devices = new FakeDevices();
        devices.Items.Add(FakeDevices.Observation(Stick, true));
        var store = new FakeObservations();
        var service = Create(devices, store);
        await service.RefreshAsync();
        await service.RefreshAsync();
        Assert.Single(store.Added);
    }

    [Fact]
    public async Task A_device_Windows_no_longer_reports_is_never_shown_as_connected()
    {
        var devices = new FakeDevices();
        devices.Items.Add(FakeDevices.Observation(Stick, true));
        var store = new FakeObservations();
        await Create(devices, store).RefreshAsync();
        devices.Items.Clear();
        await Task.Delay(20);

        var record = Assert.Single(await Create(devices, store).RefreshAsync());
        Assert.Null(record.Device.IsConnected);
    }
}
