// SPDX-License-Identifier: GPL-3.0-or-later
using OpenUSBStudio.Core.Diagnostics;
using OpenUSBStudio.Core.Evidence;
using OpenUSBStudio.Core.Identity;
using OpenUSBStudio.Core.Models;
using OpenUSBStudio.Core.Platform;
using OpenUSBStudio.Services;
using Xunit;

namespace OpenUSBStudio.Tests;

public class DiagnosticsTests
{
    private static readonly DeviceIdentity Id = new("test-pc", @"USB\VID_1234&PID_ABCD\SN1");

    private static DeviceFacts Facts(bool? connected, int? problem) => new(
        new UsbDevice { Identity = Id, IsConnected = connected }, problem, "USB\\ROOT", DateTimeOffset.UtcNow, []);

    [Theory]
    [InlineData(22, "DISABLED")]
    [InlineData(28, "MISSING_DRIVER")]
    [InlineData(43, "DEVICE_PROBLEM")]
    public void Problem_codes_become_findings(int code, string expected) =>
        Assert.Equal(expected, Assert.Single(DiagnosticEngine.Run([Facts(true, code)], [])).Code);

    [Fact]
    public void An_absent_device_gets_no_state_findings() =>
        Assert.Empty(DiagnosticEngine.Run([Facts(null, 43)], []));

    [Fact]
    public void Reconnecting_needs_several_removals_close_together()
    {
        DeviceEvent Removed(int minute) => new(Id, DeviceEventType.Removed,
            new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddMinutes(minute), SourceKind.DeviceNotification);
        Assert.Empty(DiagnosticEngine.Run([], [Removed(0), Removed(10), Removed(20)]));
        Assert.Single(DiagnosticEngine.Run([], [Removed(0), Removed(1), Removed(2)]));
    }

    [Fact]
    public void Root_hubs_and_absent_devices_are_not_disabled()
    {
        var root = new UsbDevice { Identity = new("test-pc", @"USB\ROOT_HUB30\4&1&0&0"), IsConnected = true };
        Assert.NotNull(DeviceManagementService.Refusal(DeviceAction.Disable, root));
        var absent = new UsbDevice { Identity = Id };
        Assert.NotNull(DeviceManagementService.Refusal(DeviceAction.Eject, absent));
        Assert.Null(DeviceManagementService.Refusal(DeviceAction.Uninstall, absent));
    }
}

public class DiagnosticsServiceTests
{
    private sealed class NoBus : ITopologySource
    {
        public Core.Usb.BusData Read(CancellationToken ct) => new([], [], new Dictionary<string, string>());
    }

    [Fact]
    public async Task A_problem_that_has_cleared_is_not_reported_from_older_evidence()
    {
        var folder = Directory.CreateTempSubdirectory("ousb").FullName;
        try
        {
            var database = new Persistence.Database(
                Persistence.SqliteConnectionFactory.ForFile(Path.Combine(folder, "d.db"), pooling: false));
            await database.MigrateAsync();
            var devices = new FakeDevices();
            var inventory = new DeviceInventoryService(devices, new FakeObservations(), new FakeCorrelations(),
                UsbIds.UsbIdDatabase.Load());
            var service = new DiagnosticsService(inventory, new TopologyService(new NoBus()),
                new Persistence.EventRepository(database), new Persistence.FindingRepository(database));
            const string id = @"USB\VID_1234&PID_ABCD\SN1";

            devices.Items.Add(FakeDevices.Observation(id, true,
                (PropertyNames.ProblemCode, "22"), (PropertyNames.Parent, "USB\\ROOT")));
            Assert.Contains(await service.RunAsync(), f => f.Code == "DISABLED");

            devices.Items[0] = FakeDevices.Observation(id, true, (PropertyNames.Parent, "USB\\ROOT"));
            Assert.DoesNotContain(await service.RunAsync(), f => f.Code == "DISABLED");
        }
        finally { Directory.Delete(folder, recursive: true); }
    }
}
