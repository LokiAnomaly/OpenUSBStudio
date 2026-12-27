// SPDX-License-Identifier: GPL-3.0-or-later
using System.Data.Common;
using System.Globalization;

namespace OpenUSBStudio.Persistence;

internal static class Sql
{
    public static DbCommand Command(DbConnection connection, DbTransaction? transaction, string sql,
        params object?[] values)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        // Values bind by position to $p0, $p1, …
        for (var i = 0; i < values.Length; i++)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = "$p" + i.ToString(CultureInfo.InvariantCulture);
            parameter.Value = values[i] switch
            {
                null => DBNull.Value,
                DateTimeOffset time => Time(time),
                Enum value => value.ToString(),
                var other => other,
            };
            command.Parameters.Add(parameter);
        }
        return command;
    }

    public static int Execute(DbConnection connection, DbTransaction? transaction, string sql, params object?[] values)
    {
        using var command = Command(connection, transaction, sql, values);
        return command.ExecuteNonQuery();
    }

    public static List<T> Query<T>(DbConnection connection, CancellationToken ct, Func<DbDataReader, T> map,
        string sql, params object?[] values)
    {
        using var command = Command(connection, null, sql, values);
        using var reader = command.ExecuteReader();
        var rows = new List<T>();
        while (reader.Read())
        {
            ct.ThrowIfCancellationRequested();
            rows.Add(map(reader));
        }
        return rows;
    }

    // Fixed-width UTC text, so that text order is time order.
    public static string Time(DateTimeOffset value) => value.UtcDateTime.ToString("O", CultureInfo.InvariantCulture);

    public static DateTimeOffset Time(this DbDataReader reader, int i) =>
        DateTimeOffset.Parse(reader.GetString(i), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

    public static string? Text(this DbDataReader reader, int i) => reader.IsDBNull(i) ? null : reader.GetString(i);
    public static long? Long(this DbDataReader reader, int i) => reader.IsDBNull(i) ? null : reader.GetInt64(i);
    public static int? Int(this DbDataReader reader, int i) => (int?)reader.Long(i);
    public static T Name<T>(this DbDataReader reader, int i) where T : struct, Enum => Enum.Parse<T>(reader.GetString(i));
}
