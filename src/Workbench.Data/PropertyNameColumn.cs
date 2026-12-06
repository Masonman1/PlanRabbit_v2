using Dapper;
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

        if (HasColumn(connection, transaction, table, "Name"))
            return;

        if (!HasColumn(connection, transaction, table, "Label"))
            return;

        connection.Execute(
            "ALTER TABLE " + table + " RENAME COLUMN Label TO Name",
            transaction: transaction);
    }

    private static bool HasColumn(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        string table,
        string column)
    {
        var present = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM pragma_table_info('" + table + "') WHERE name = '" + column + "'",
            transaction: transaction);
        return present != 0;
    }
}
