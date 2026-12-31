// SPDX-License-Identifier: GPL-3.0-or-later
using OpenUSBStudio.Core.Abstractions;
using OpenUSBStudio.Core.Evidence;
using OpenUSBStudio.Core.Identity;
using OpenUSBStudio.Core.Models;

namespace OpenUSBStudio.Persistence;

public sealed class EventRepository(Database database) : IEventRepository
{
    public Task AddDeviceEventAsync(DeviceEvent item, CancellationToken ct = default) => Task.Run(() =>
    {
        using var connection = database.Open();
        Sql.Execute(connection, null, """
            INSERT INTO device_events (machine_id, instance_id, type, occurred_utc, source, detail)
            VALUES ($p0, $p1, $p2, $p3, $p4, $p5)
            """, item.Identity.MachineId, item.Identity.InstanceId, item.Type, item.OccurredUtc, item.Source, item.Detail);
    }, ct);

    public Task<IReadOnlyList<DeviceEvent>> GetDeviceEventsAsync(int limit, CancellationToken ct = default) =>
        Task.Run<IReadOnlyList<DeviceEvent>>(() =>
        {
            using var connection = database.Open();
            return Sql.Query(connection, ct,
                r => new DeviceEvent(new DeviceIdentity(r.GetString(0), r.GetString(1)), r.Name<DeviceEventType>(2),
                    r.Time(3), r.Name<SourceKind>(4), r.Text(5)),
                """
                SELECT machine_id, instance_id, type, occurred_utc, source, detail
                FROM device_events ORDER BY occurred_utc DESC, id DESC LIMIT $p0
                """, limit);
        }, ct);

    public Task ClearDeviceEventsAsync(CancellationToken ct = default) => Task.Run(() =>
    {
        using var connection = database.Open();
        Sql.Execute(connection, null, "DELETE FROM device_events");
    }, ct);

    public Task ClearStorageEventsAsync(CancellationToken ct = default) => Task.Run(() =>
    {
        using var connection = database.Open();
        Sql.Execute(connection, null, "DELETE FROM storage_events");
    }, ct);

    public Task<bool> AddStorageEventAsync(StorageEvent e, CancellationToken ct = default) => Task.Run(() =>
    {
        using var connection = database.Open();
        return Sql.Execute(connection, null, """
            INSERT INTO storage_events (machine_id, channel, event_id, record_id, event_utc, collected_utc, raw_xml,
                disk_number, vendor, product, revision, serial_number, parent_id, capacity_bytes, bus_type, file_system)
            VALUES ($p0, $p1, $p2, $p3, $p4, $p5, $p6, $p7, $p8, $p9, $p10, $p11, $p12, $p13, $p14, $p15)
            ON CONFLICT (machine_id, channel, record_id, event_utc) DO NOTHING
            """, e.MachineId, e.Channel, e.EventId, e.RecordId, e.EventUtc, e.CollectedUtc, e.RawXml, e.DiskNumber,
            e.Vendor, e.Product, e.Revision, e.SerialNumber, e.ParentId, e.CapacityBytes, e.BusType, e.FileSystem) == 1;
    }, ct);

    public Task<IReadOnlyList<StorageEvent>> GetStorageEventsAsync(int limit, CancellationToken ct = default) =>
        Task.Run<IReadOnlyList<StorageEvent>>(() =>
        {
            using var connection = database.Open();
            return Sql.Query(connection, ct,
                r => new StorageEvent(r.GetString(0), r.GetString(1), (int)r.GetInt64(2), r.GetInt64(3), r.Time(4),
                    r.Time(5), r.GetString(6), r.Int(7), r.Text(8), r.Text(9), r.Text(10), r.Text(11), r.Text(12),
                    r.Long(13), r.Int(14), r.Text(15)),
                """
                SELECT machine_id, channel, event_id, record_id, event_utc, collected_utc, raw_xml, disk_number,
                    vendor, product, revision, serial_number, parent_id, capacity_bytes, bus_type, file_system
                FROM storage_events ORDER BY event_utc DESC, id DESC LIMIT $p0
                """, limit);
        }, ct);
}
