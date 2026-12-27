// SPDX-License-Identifier: GPL-3.0-or-later
using OpenUSBStudio.Core.Evidence;
using OpenUSBStudio.Core.Identity;
using OpenUSBStudio.Core.Models;
using Xunit;

namespace OpenUSBStudio.Tests;

public class IdentityTests
{
    // Synthetic IDs, not captured from hardware.
    private const string Stick = @"USB\VID_1234&PID_ABCD\SERIAL01";
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static DeviceObservation Seen(SourceKind source, int minutes, params (string Name, string? Value)[] values) =>
        new(new DeviceIdentity("pc", Stick), source, Start.AddMinutes(minutes),
            values.Select(v => new PropertyEvidence(v.Name, v.Value, "test",
                Status: v.Value is null ? ReadStatus.Failed : ReadStatus.Ok)).ToList());

    private static UsbDevice Device(string instance, bool? connected = null, Guid? container = null, string machine = "pc")
    {
        var id = InstanceId.TryParse(instance)!;
        return new UsbDevice
        {
            Identity = new DeviceIdentity(machine, instance), Vid = id.Vid, Pid = id.Pid,
            SerialNumber = id.SerialNumber, IsConnected = connected, ContainerId = container,
        };
    }

    [Fact]
    public void Parses_vid_pid_and_serial()
    {
        var id = InstanceId.TryParse(Stick)!;
        Assert.Equal((ushort?)0x1234, id.Vid);
        Assert.Equal((ushort?)0xABCD, id.Pid);
        Assert.Equal("SERIAL01", id.SerialNumber);
    }

    [Fact]
    public void A_generated_suffix_is_not_a_serial()
    {
        var id = InstanceId.TryParse(@"USB\VID_1234&PID_ABCD&MI_01\7&1a2b3c&0&0001")!;
        Assert.Null(id.SerialNumber);
        Assert.Equal((byte?)1, id.InterfaceNumber);
    }

    [Fact]
    public void Storage_serial_loses_the_logical_unit() =>
        Assert.Equal("SERIAL01", InstanceId.TryParse(@"USBSTOR\Disk&Ven_A&Prod_B&Rev_1\SERIAL01&0")!.SerialNumber);

    [Fact]
    public void Missing_or_bad_parts_stay_unknown()
    {
        Assert.Null(InstanceId.TryParse("nonsense"));
        Assert.Null(InstanceId.TryParse(null));
        Assert.Null(InstanceId.TryParse(@"USB\ROOT_HUB30\4&1&0&0")!.Vid);
        Assert.Null(InstanceId.TryParse(@"USB\VID_ZZZZ&PID_1\X1")!.Vid);
    }

    [Fact]
    public void Revision_comes_from_the_hardware_id() =>
        Assert.Equal("0100", InstanceId.RevisionFromHardwareId(@"USB\VID_1234&PID_ABCD&REV_0100"));

    [Fact]
    public void Identity_ignores_case_but_not_machine()
    {
        Assert.Equal(new DeviceIdentity("PC", Stick.ToLowerInvariant()), new DeviceIdentity("pc", Stick));
        Assert.False(new DeviceIdentity("other", Stick).Equals(new DeviceIdentity("pc", Stick)));
    }

    [Fact]
    public void A_failed_read_keeps_the_older_value()
    {
        var result = DeviceProjector.Project(
            [Seen(SourceKind.Registry, 0, (PropertyNames.FriendlyName, "Stick")),
             Seen(SourceKind.SetupApi, 1, (PropertyNames.FriendlyName, null))], Start);
        Assert.Equal("Stick", result.Device.FriendlyName);
        Assert.Equal(SourceKind.Registry, result.Provenance[PropertyNames.FriendlyName].Observation.Source);
    }

    [Fact]
    public void Only_a_current_live_source_can_say_connected()
    {
        var registry = Seen(SourceKind.Registry, 5, (PropertyNames.IsPresent, "True"));
        var earlierRun = Seen(SourceKind.SetupApi, -5, (PropertyNames.IsPresent, "True"));
        Assert.Null(DeviceProjector.Project([registry, earlierRun], Start).Device.IsConnected);

        var now = Seen(SourceKind.SetupApi, 6, (PropertyNames.IsPresent, "False"));
        Assert.Equal((bool?)false, DeviceProjector.Project([registry, earlierRun, now], Start).Device.IsConnected);
    }

    [Fact]
    public void Model_alone_and_missing_serials_do_not_correlate()
    {
        Assert.Empty(Correlator.Correlate(Device(Stick), Device(@"USB\VID_1234&PID_ABCD\SERIAL02")));
        Assert.Empty(Correlator.Correlate(
            Device(@"USB\VID_1234&PID_ABCD\5&1&0&1"), Device(@"USB\VID_1234&PID_ABCD\5&1&0&2")));
    }

    [Fact]
    public void Same_serial_is_a_link_and_two_present_at_once_is_a_duplicate()
    {
        const string storage = @"USBSTOR\Disk&Ven_A&Prod_B\SERIAL01&0";
        var other = Device(Stick, connected: true, machine: "other");
        Assert.Equal(CorrelationKind.SameSerial, Correlator.Correlate(Device(Stick, true), other).Single().Kind);

        var twin = new UsbDevice
        {
            Identity = new DeviceIdentity("pc", storage), Vid = 0x1234, Pid = 0xABCD,
            SerialNumber = "SERIAL01", IsConnected = true,
        };
        Assert.Equal(CorrelationKind.DuplicateSerial, Correlator.Correlate(Device(Stick, true), twin).Single().Kind);
    }

    [Fact]
    public void Containers_group_devices_except_the_computers_own()
    {
        var shared = Guid.NewGuid();
        const string second = @"USB\VID_9999&PID_0001\X1";
        Assert.Equal(CorrelationKind.SameContainer,
            Correlator.Correlate(Device(Stick, container: shared), Device(second, container: shared)).Single().Kind);
        var system = new Guid("00000000-0000-0000-ffff-ffffffffffff");
        Assert.Empty(Correlator.Correlate(Device(Stick, container: system), Device(second, container: system)));
    }
}
