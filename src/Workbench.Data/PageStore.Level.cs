using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class PageStore
{
    public double LevelOf(string pageId)
    {
        if (string.IsNullOrEmpty(pageId) || !JobStore.IsOpen || string.IsNullOrEmpty(JobStore.OpenFolder))
            return 0;

        var folder = JobStore.OpenFolder;
        if (!JobStore.IsComplete(folder))
            return 0;

        using var connection = Connect(folder);
        using var transaction = connection.BeginTransaction();
        if (!JobSqlite.TableExists(connection, transaction, "Page") || !LevelColumnExists(connection, transaction))
        {
            transaction.Commit();
            return 0;
        }

        var level = FindLevel(connection, transaction, pageId);
        transaction.Commit();
        return level ?? 0;
    }

    // Writes Page.LevelDegrees only. Rotation, the TIFF file, and geometry points stay as stored.
    public double Level(string pageId, double degrees)
    {
        if (!JobStore.IsOpen || string.IsNullOrEmpty(JobStore.OpenFolder))
            throw new InvalidOperationException("A job is not open.");

        if (string.IsNullOrEmpty(pageId))
            throw new ArgumentException("A page is required.");

        if (!double.IsFinite(degrees))
            throw new ArgumentException("Level angle is not finite.");

        var folder = JobStore.OpenFolder;
        if (!JobStore.IsComplete(folder))
            throw new ArgumentException("Incomplete job folder is refused.");

        using var connection = Connect(folder);
        using var transaction = connection.BeginTransaction();
        if (!JobSqlite.TableExists(connection, transaction, "Page"))
            throw new InvalidOperationException("Page is not stored.");

        EnsureLevelColumn(connection, transaction);
        var updated = connection.Execute(
            """
            UPDATE Page
            SET LevelDegrees = @degrees
            WHERE Id = @pageId
            """,
            new { degrees, pageId },
            transaction);
        if (updated != 1)
            throw new InvalidOperationException("Page is not stored.");

        transaction.Commit();
        return degrees;
    }

    private static void EnsureLevelColumn(SqliteConnection connection, SqliteTransaction transaction)
    {
        if (LevelColumnExists(connection, transaction))
            return;

        connection.Execute(
            "ALTER TABLE Page ADD COLUMN LevelDegrees REAL NOT NULL DEFAULT 0",
            transaction: transaction);
    }

    private static bool LevelColumnExists(SqliteConnection connection, SqliteTransaction transaction)
    {
        var count = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM pragma_table_info('Page') WHERE name = 'LevelDegrees'",
            transaction: transaction);
        return count != 0;
    }

    private static double? FindLevel(SqliteConnection connection, SqliteTransaction transaction, string pageId)
    {
        var row = connection.QuerySingleOrDefault<LevelRow>(
            "SELECT LevelDegrees FROM Page WHERE Id = @pageId",
            new { pageId },
            transaction);
        if (row is null || !double.IsFinite(row.LevelDegrees))
            return null;

        return row.LevelDegrees;
    }

    private sealed class LevelRow
    {
        public double LevelDegrees { get; set; }
    }
}
