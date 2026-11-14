using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public static class JobSqlite
{
    public static bool TableExists(SqliteConnection connection, string name)
    {
        return TableExists(connection, null, name);
    }

    public static bool TableExists(SqliteConnection connection, SqliteTransaction? transaction, string name)
    {
        var count = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = @Name",
            new { Name = name },
            transaction);
        return count != 0;
    }

    public static void RequireColumns(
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

    public static SqliteConnection Open(string jobFolder, SqliteOpenMode mode)
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(jobFolder, "project.sqlite"),
            Mode = mode,
            ForeignKeys = true,
            Pooling = false,
            DefaultTimeout = 1
        };
        var connection = new SqliteConnection(builder.ConnectionString);
        try
        {
            connection.Open();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }
}
