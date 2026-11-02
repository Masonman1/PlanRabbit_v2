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
}
