// SPDX-License-Identifier: GPL-3.0-or-later
using System.Data.Common;
using Microsoft.Data.Sqlite;

namespace OpenUSBStudio.Persistence;

public static class SqliteConnectionFactory
{
    public static Func<DbConnection> ForFile(string path, bool pooling = true)
    {
        var text = new SqliteConnectionStringBuilder { DataSource = path, ForeignKeys = true, Pooling = pooling }.ToString();
        return () => new SqliteConnection(text);
    }
}
