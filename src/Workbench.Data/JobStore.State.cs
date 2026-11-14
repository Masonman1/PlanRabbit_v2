using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class JobStore
{
    public void WriteState(string key, string value)
    {
        if (_held is null)
            throw new InvalidOperationException("A job is not open.");

        if (string.IsNullOrEmpty(key))
            throw new ArgumentException("Key is required.");

        JobSqlite.RequireColumns(_held, null, "UiState", "Key", "Value");
        _held.Execute(
            """
            INSERT INTO UiState (Key, Value)
            VALUES (@Key, @Value)
            ON CONFLICT(Key) DO UPDATE SET Value = excluded.Value
            """,
            new { Key = key, Value = value });
    }

    public string? ReadState(string key)
    {
        if (_held is null)
            throw new InvalidOperationException("A job is not open.");

        JobSqlite.RequireColumns(_held, null, "UiState", "Key", "Value");
        return _held.QuerySingleOrDefault<string>(
            "SELECT Value FROM UiState WHERE Key = @Key",
            new { Key = key });
    }
}
