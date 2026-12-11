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

    public static bool HasColumn(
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

    public static void RequireForeignKeys(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        string table,
        params string[] parents)
    {
        if (!TableExists(connection, transaction, table))
            throw new InvalidOperationException(table + " is missing.");

        foreach (var parent in parents)
        {
            var split = parent.Split('.');
            var parentTable = split[0];
            var parentColumn = split[1];
            var present = connection.ExecuteScalar<long>(
                "SELECT COUNT(*) FROM pragma_foreign_key_list('" + table + "') WHERE \"table\" = '" + parentTable + "' AND \"to\" = '" + parentColumn + "'",
                transaction: transaction);
            if (present == 0)
                throw new InvalidOperationException(table + " is missing " + parentColumn + ".");
        }
    }

    public static SqliteConnection Open(
        string jobFolder,
        SqliteOpenMode mode,
        bool? foreignKeys = true,
        bool pooling = false,
        int defaultTimeout = 1,
        bool disposeOnOpenFailure = true)
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(jobFolder, "project.sqlite"),
            Mode = mode,
            Pooling = pooling,
            DefaultTimeout = defaultTimeout
        };
        if (foreignKeys is not null)
            builder.ForeignKeys = foreignKeys;

        var connection = new SqliteConnection(builder.ConnectionString);
        try
        {
            connection.Open();
            if (mode != SqliteOpenMode.ReadOnly)
                SqliteWal.Apply(connection);

            return connection;
        }
        catch
        {
            if (disposeOnOpenFailure)
                connection.Dispose();

            throw;
        }
    }

    public static SqliteConnection OpenJob(string? folder)
    {
        var path = JobStore.FolderOf(folder);
        if (string.IsNullOrEmpty(path))
            throw new InvalidOperationException("A job is not open.");

        if (!JobStore.IsComplete(path))
            throw new ArgumentException("Incomplete job folder is refused.");

        return JobSqlite.Open(path, SqliteOpenMode.ReadWrite);
    }
}
