// SPDX-License-Identifier: GPL-3.0-or-later
using System.Data.Common;
using System.Globalization;
using OpenUSBStudio.Core.Abstractions;

namespace OpenUSBStudio.Persistence;

public sealed class Database(Func<DbConnection> connect) : IHistoryMaintenance
{
    public static int SchemaVersion => Migrations.All.Count;

    /// <summary>Creates or upgrades the schema. Refuses a database written by a newer version.</summary>
    public Task MigrateAsync(CancellationToken ct = default) => Task.Run(() =>
    {
        using (var setup = Open())
        using (var wal = Sql.Command(setup, null, "PRAGMA journal_mode=WAL"))
            wal.ExecuteNonQuery();

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        int version;
        using (var read = Sql.Command(connection, transaction, "PRAGMA user_version"))
            version = Convert.ToInt32(read.ExecuteScalar(), CultureInfo.InvariantCulture);
        if (version > SchemaVersion)
            throw new InvalidOperationException(
                $"The database has schema {version}; this version of the application knows {SchemaVersion}.");

        for (var i = version; i < SchemaVersion; i++)
        {
            ct.ThrowIfCancellationRequested();
            Sql.Execute(connection, transaction, Migrations.All[i]);
            Sql.Execute(connection, transaction, $"PRAGMA user_version = {i + 1}");
        }
        transaction.Commit();
    }, ct);

    public Task ClearHistoryAsync(CancellationToken ct = default) => Task.Run(() =>
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        foreach (var table in new[] { "observation_properties", "observations", "devices", "device_events",
                     "storage_events", "findings", "correlations" })
            Sql.Execute(connection, transaction, $"DELETE FROM {table}");
        transaction.Commit();
    }, ct);

    internal DbConnection Open()
    {
        var connection = connect();
        connection.Open();
        return connection;
    }
}
