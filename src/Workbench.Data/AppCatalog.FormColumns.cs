using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class AppCatalog
{
    private static void EnsureFormColumns(SqliteConnection connection)
    {
        EnsureColumn(connection, "ToolTemplate", "FormGridWidth", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(connection, "ToolTemplate", "FormGridHeight", "TEXT NOT NULL DEFAULT ''");
        EnsureBagColumns(connection, "DefaultProperty");
        EnsureBagColumns(connection, "ToolBag");
    }

    private static void EnsureBagColumns(SqliteConnection connection, string table)
    {
        EnsureColumn(connection, table, "OnForm", "INTEGER NOT NULL DEFAULT 0");
        EnsureColumn(connection, table, "FormOrder", "INTEGER NOT NULL DEFAULT 0");
        EnsureColumn(connection, table, "FormWidth", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(connection, table, "FormHeight", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(connection, table, "FormX", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(connection, table, "FormY", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(connection, table, "FormLabelGap", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(connection, table, "FormLeadingGap", "TEXT NOT NULL DEFAULT ''");
    }

    private static void EnsureColumn(
        SqliteConnection connection,
        string table,
        string column,
        string definition)
    {
        if (!JobSqlite.TableExists(connection, table))
            return;

        var present = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM pragma_table_info('" + table + "') WHERE name = '" + column + "'");
        if (present != 0)
            return;

        connection.Execute("ALTER TABLE " + table + " ADD COLUMN " + column + " " + definition);
    }
}
