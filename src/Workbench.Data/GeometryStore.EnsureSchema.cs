using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class GeometryStore
{
    private static void RequireSchema(SqliteConnection connection)
    {
        RequireColumns(connection, null, "GeometryInstance", "Id", "ToolId", "Name", "Color", "Type");
        RequireColumns(connection, null, "GeometryBag", "InstanceId", "PropertyKey", "Value");
        RequireColumns(connection, null, "GeometrySection", "Id", "InstanceId", "PageId", "Length", "Closed");
        RequireColumns(connection, null, "GeometryPoint", "SectionId", "Ordinal", "X", "Y");
        RequireColumns(connection, null, "GeometryEdgeFlag", "SectionId", "Ordinal", "Flag");
    }

    private static void RequireColumns(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        string table,
        params string[] columns)
    {
        if (!JobSqlite.TableExists(connection, transaction, table))
            throw new InvalidOperationException(table + " is missing.");

        foreach (var column in columns)
        {
            var present = connection.ExecuteScalar<long>(
                "SELECT COUNT(*) FROM pragma_table_info('" + table + "') WHERE name = '" + column + "'",
                transaction: transaction);
            if (present == 0)
                throw new InvalidOperationException(table + " is missing " + column + ".");
        }
    }
}
