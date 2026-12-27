// SPDX-License-Identifier: GPL-3.0-or-later
using OpenUSBStudio.Core.Abstractions;
using OpenUSBStudio.Core.Evidence;
using OpenUSBStudio.Core.Identity;
using OpenUSBStudio.Core.Models;

namespace OpenUSBStudio.Persistence;

public sealed class FindingRepository(Database database) : IFindingRepository
{
    public Task AddAsync(DiagnosticFinding f, CancellationToken ct = default) => Task.Run(() =>
    {
        using var connection = database.Open();
        Sql.Execute(connection, null, """
            INSERT INTO findings (code, machine_id, instance_id, observed, source, observed_utc, confidence,
                establishes, does_not_establish)
            VALUES ($p0, $p1, $p2, $p3, $p4, $p5, $p6, $p7, $p8)
            """, f.Code, f.Device?.MachineId, f.Device?.InstanceId, f.Observed, f.Source, f.ObservedUtc,
            f.Confidence, f.Establishes, f.DoesNotEstablish);
    }, ct);

    public Task<IReadOnlyList<DiagnosticFinding>> GetAllAsync(CancellationToken ct = default) =>
        Task.Run<IReadOnlyList<DiagnosticFinding>>(() =>
        {
            using var connection = database.Open();
            return Sql.Query(connection, ct,
                r => new DiagnosticFinding(r.GetString(0),
                    r.IsDBNull(1) ? null : new DeviceIdentity(r.GetString(1), r.GetString(2)),
                    r.GetString(3), r.GetString(4), r.Time(5), r.Name<Confidence>(6), r.GetString(7), r.GetString(8)),
                """
                SELECT code, machine_id, instance_id, observed, source, observed_utc, confidence,
                    establishes, does_not_establish
                FROM findings ORDER BY observed_utc DESC, id DESC
                """);
        }, ct);
}

public sealed class CorrelationRepository(Database database) : ICorrelationRepository
{
    public Task ReplaceAllAsync(IReadOnlyCollection<Correlation> correlations, CancellationToken ct = default) =>
        Task.Run(() =>
        {
            using var connection = database.Open();
            using var transaction = connection.BeginTransaction();
            Sql.Execute(connection, transaction, "DELETE FROM correlations");
            foreach (var c in correlations)
            {
                ct.ThrowIfCancellationRequested();
                Sql.Execute(connection, transaction, "INSERT INTO correlations VALUES ($p0, $p1, $p2, $p3, $p4, $p5)",
                    c.First.MachineId, c.First.InstanceId, c.Second.MachineId, c.Second.InstanceId, c.Kind, c.Confidence);
            }
            transaction.Commit();
        }, ct);

    public Task<IReadOnlyList<Correlation>> GetAllAsync(CancellationToken ct = default) =>
        Task.Run<IReadOnlyList<Correlation>>(() =>
        {
            using var connection = database.Open();
            return Sql.Query(connection, ct,
                r => new Correlation(new DeviceIdentity(r.GetString(0), r.GetString(1)),
                    new DeviceIdentity(r.GetString(2), r.GetString(3)), r.Name<CorrelationKind>(4), r.Name<Confidence>(5)),
                "SELECT * FROM correlations");
        }, ct);
}

public sealed class SettingsRepository(Database database) : ISettingsRepository
{
    public Task SetAsync(string key, string value, CancellationToken ct = default) => Task.Run(() =>
    {
        using var connection = database.Open();
        Sql.Execute(connection, null,
            "INSERT INTO settings VALUES ($p0, $p1) ON CONFLICT (key) DO UPDATE SET value = excluded.value", key, value);
    }, ct);

    public Task<string?> GetAsync(string key, CancellationToken ct = default) => Task.Run(() =>
    {
        using var connection = database.Open();
        return Sql.Query(connection, ct, r => r.GetString(0), "SELECT value FROM settings WHERE key = $p0", key)
            .SingleOrDefault();
    }, ct);
}
