// SPDX-License-Identifier: GPL-3.0-or-later
using OpenUSBStudio.Core.Abstractions;
using OpenUSBStudio.Core.Identity;
using OpenUSBStudio.Core.Models;
using OpenUSBStudio.Core.Platform;
using OpenUSBStudio.Services;
using Xunit;

namespace OpenUSBStudio.Tests;

public sealed class MonitorTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("ousb").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private sealed class Notifications : IDeviceNotifications
    {
        public event Action<DeviceChange>? Changed;
        public void Send(string id, bool arrived, DateTimeOffset at) => Changed?.Invoke(new(id, arrived, at));
        public void Start() { }
        public void Stop() { }
        public void Dispose() { }
    }

    private sealed class Events : IEventRepository
    {
        public List<DeviceEvent> Added { get; } = [];
        public Task AddDeviceEventAsync(DeviceEvent item, CancellationToken ct = default)
        {
            Added.Add(item);
            return Task.CompletedTask;
        }
        public Task<IReadOnlyList<DeviceEvent>> GetDeviceEventsAsync(int limit, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<DeviceEvent>>(Added);
        public Task ClearDeviceEventsAsync(CancellationToken ct = default)
        {
            Added.Clear();
            return Task.CompletedTask;
        }
        public Task ClearStorageEventsAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task<bool> AddStorageEventAsync(StorageEvent item, CancellationToken ct = default) => Task.FromResult(true);
        public Task<IReadOnlyList<StorageEvent>> GetStorageEventsAsync(int limit, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<StorageEvent>>([]);
    }

    [Fact]
    public void Records_each_change_once_and_keeps_quick_replugs()
    {
        var notifications = new Notifications();
        var events = new Events();
        var log = new RollingLog(Path.Combine(_folder, "log.csv"));
        var start = DateTimeOffset.UtcNow;
        using (var monitor = new MonitorService(notifications, new FakeDevices(), events, log, TimeSpan.Zero))
        {
            monitor.LogToFile = true;
            notifications.Send(@"USB\VID_1&PID_2\A", true, start);
            notifications.Send(@"usb\vid_1&pid_2\a", true, start.AddMilliseconds(5)); // second interface
            notifications.Send(@"USB\VID_1&PID_2\A", false, start.AddMilliseconds(50));
            notifications.Send(@"USB\VID_1&PID_2\A", true, start.AddMilliseconds(100)); // quick replug
        }
        Assert.Equal(new[] { DeviceEventType.Arrived, DeviceEventType.Removed, DeviceEventType.Arrived },
            events.Added.Select(e => e.Type));
        Assert.Equal(3, File.ReadAllLines(log.Path).Length);
    }

    [Fact]
    public void Log_rotates_and_keeps_a_limited_number_of_files()
    {
        var path = Path.Combine(_folder, "r.csv");
        var log = new RollingLog(path, maxBytes: 20, keep: 2);
        for (var i = 0; i < 6; i++) log.Append("0123456789", i.ToString());
        Assert.Equal(3, Directory.GetFiles(_folder, "r.csv*").Length);
        Assert.Contains("5", File.ReadAllText(path));
    }

    [Theory]
    [InlineData(@"\\?\USB#VID_1234&PID_ABCD#SN1#{a5dcbf10-6530-11d2-901f-00c04fb951ed}", @"USB\VID_1234&PID_ABCD\SN1")]
    [InlineData(@"\\?\garbage", null)]
    public void Instance_id_is_read_from_an_interface_path(string path, string? expected) =>
        Assert.Equal(expected, InstanceId.FromInterfacePath(path));
}
