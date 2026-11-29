using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class JobStore
{
    public void WriteState(string key, string value)
    {
        WriteState(_held, key, value);
    }

    public void WriteState(SqliteConnection? held, string key, string value)
    {
        if (held is null)
            throw new InvalidOperationException("A job is not open.");

        if (string.IsNullOrEmpty(key))
            throw new ArgumentException("Key is required.");

        JobSqlite.RequireColumns(held, null, "UiState", "Key", "Value");
        held.Execute(
            """
            INSERT INTO UiState (Key, Value)
            VALUES (@Key, @Value)
            ON CONFLICT(Key) DO UPDATE SET Value = excluded.Value
            """,
            new { Key = key, Value = value });
    }

    public string? ReadState(string key)
    {
        return ReadState(_held, key);
    }

    public string? ReadState(SqliteConnection? held, string key)
    {
        if (held is null)
            throw new InvalidOperationException("A job is not open.");

        JobSqlite.RequireColumns(held, null, "UiState", "Key", "Value");
        return held.QuerySingleOrDefault<string>(
            "SELECT Value FROM UiState WHERE Key = @Key",
            new { Key = key });
    }
}
