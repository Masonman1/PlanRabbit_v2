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

        EnsureUiState(_held);
        _held.Execute(
            """
            INSERT INTO UiState (Key, Value)
            VALUES (@Key, @Value)
            ON CONFLICT(Key) DO UPDATE SET Value = excluded.Value
            """,
            new { Key = key, Value = value ?? "" });
    }

    public string? ReadState(string key)
    {
        if (_held is null)
            throw new InvalidOperationException("A job is not open.");

        if (!JobSqlite.TableExists(_held, "UiState"))
            return null;

        return _held.QuerySingleOrDefault<string>(
            "SELECT Value FROM UiState WHERE Key = @Key",
            new { Key = key });
    }

    private static void EnsureUiState(SqliteConnection connection)
    {
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS UiState (
                Key TEXT NOT NULL PRIMARY KEY,
                Value TEXT NOT NULL
            )
            """);
    }
}
