using Microsoft.Data.Sqlite;

namespace Workbench.Data;

internal static class PropertyNameColumn
{
    internal static void UseName(SqliteConnection connection, SqliteTransaction? transaction, string table)
    {
        if (table is not ("DefaultProperty" or "ToolBag" or "GeometryBag"))
            throw new InvalidOperationException(table + " is not a property bag.");

        if (!JobSqlite.TableExists(connection, transaction, table))
            return;

        JobSqlite.RequireColumns(connection, transaction, table, "Name");
    }
}
