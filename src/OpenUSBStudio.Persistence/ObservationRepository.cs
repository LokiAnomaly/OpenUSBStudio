// SPDX-License-Identifier: GPL-3.0-or-later
using OpenUSBStudio.Core.Abstractions;
using OpenUSBStudio.Core.Evidence;
using OpenUSBStudio.Core.Identity;

namespace OpenUSBStudio.Persistence;

public sealed class ObservationRepository(Database database) : IObservationRepository
{
    public Task AddAsync(DeviceObservation observation, CancellationToken ct = default) => Task.Run(() =>
    {
        var id = observation.Identity;
        var collected = observation.CollectedUtc;
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction();
        Sql.Execute(connection, transaction, """
            INSERT INTO devices VALUES ($p0, $p1, $p2, $p2)
            ON CONFLICT (machine_id, instance_id) DO UPDATE SET
                first_seen_utc = min(first_seen_utc, excluded.first_seen_utc),
                last_seen_utc = max(last_seen_utc, excluded.last_seen_utc)
            """, id.MachineId, id.InstanceId, collected);
        using var insert = Sql.Command(connection, transaction, """
            INSERT INTO observations (machine_id, instance_id, source, collected_utc, event_utc)
            VALUES ($p0, $p1, $p2, $p3, $p4) RETURNING id
            """, id.MachineId, id.InstanceId, observation.Source, collected, observation.EventUtc);
        var row = Convert.ToInt64(insert.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);

        for (var i = 0; i < observation.Properties.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var p = observation.Properties[i];
            Sql.Execute(connection, transaction,
                "INSERT INTO observation_properties VALUES ($p0, $p1, $p2, $p3, $p4, $p5, $p6, $p7, $p8)",
                row, i, p.Name, p.Value, p.Source, p.Origin, p.Confidence, p.Status, p.ErrorCode);
        }
        transaction.Commit();
    }, ct);

    public Task TouchAsync(DeviceIdentity identity, DateTimeOffset seenUtc, CancellationToken ct = default) =>
        Task.Run(() =>
        {
            using var connection = database.Open();
            Sql.Execute(connection, null, """
                UPDATE devices SET last_seen_utc = max(last_seen_utc, $p2)
                WHERE machine_id = $p0 AND instance_id = $p1
                """, identity.MachineId, identity.InstanceId, seenUtc);
        }, ct);

    public Task DeleteAsync(IReadOnlyCollection<DeviceIdentity> identities, CancellationToken ct = default) =>
        Task.Run(() =>
        {
            using var connection = database.Open();
            using var transaction = connection.BeginTransaction();
            foreach (var id in identities)
            {
                ct.ThrowIfCancellationRequested();
                // Observations and their properties go with the device, through the foreign keys.
                Sql.Execute(connection, transaction,
                    "DELETE FROM devices WHERE machine_id = $p0 AND instance_id = $p1", id.MachineId, id.InstanceId);
            }
            transaction.Commit();
        }, ct);

    public Task<IReadOnlyList<DeviceObservation>> GetAsync(DeviceIdentity identity, CancellationToken ct = default) =>
        Task.Run<IReadOnlyList<DeviceObservation>>(() =>
        {
            using var connection = database.Open();
            var rows = Sql.Query(connection, ct,
                r => (Id: r.GetInt64(0), Source: r.Name<SourceKind>(1), Collected: r.Time(2),
                    Event: r.IsDBNull(3) ? (DateTimeOffset?)null : r.Time(3)),
                """
                SELECT id, source, collected_utc, event_utc FROM observations
                WHERE machine_id = $p0 AND instance_id = $p1 ORDER BY collected_utc, id
                """, identity.MachineId, identity.InstanceId);

            return rows.Select(o => new DeviceObservation(identity, o.Source, o.Collected,
                Sql.Query(connection, ct,
                    r => new PropertyEvidence(r.GetString(0), r.Text(1), r.GetString(2), r.Name<ValueOrigin>(3),
                        r.Name<Confidence>(4), r.Name<ReadStatus>(5), r.Int(6)),
                    """
                    SELECT name, value, source, origin, confidence, status, error_code
                    FROM observation_properties WHERE observation_id = $p0 ORDER BY position
                    """, o.Id),
                o.Event)).ToList();
        }, ct);

    public Task<IReadOnlyList<DeviceHistory>> GetDevicesAsync(CancellationToken ct = default) =>
        Task.Run<IReadOnlyList<DeviceHistory>>(() =>
        {
            using var connection = database.Open();
            return Sql.Query(connection, ct,
                r => new DeviceHistory(new DeviceIdentity(r.GetString(0), r.GetString(1)), r.Time(2), r.Time(3)),
                "SELECT machine_id, instance_id, first_seen_utc, last_seen_utc FROM devices ORDER BY machine_id, instance_id");
        }, ct);
}
