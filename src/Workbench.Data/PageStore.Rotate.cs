using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class PageStore
{
    public int RotationOf(string pageId)
    {
        if (string.IsNullOrEmpty(pageId) || !JobStore.IsOpen || string.IsNullOrEmpty(JobStore.OpenFolder))
            return 0;

        var folder = JobStore.OpenFolder;
        if (!JobStore.IsComplete(folder))
            return 0;

        using var connection = Connect(folder);
        using var transaction = connection.BeginTransaction();
        if (!JobSqlite.TableExists(connection, transaction, "Page"))
        {
            transaction.Commit();
            return 0;
        }

        var rotation = FindRotation(connection, transaction, pageId);
        transaction.Commit();
        return rotation ?? 0;
    }

    // Writes Page.Rotation only. The TIFF file and geometry points stay as stored.
    public int Rotate(string pageId, int deltaDegrees)
    {
        if (!JobStore.IsOpen || string.IsNullOrEmpty(JobStore.OpenFolder))
            throw new InvalidOperationException("A job is not open.");

        if (string.IsNullOrEmpty(pageId))
            throw new ArgumentException("A page is required.");

        var folder = JobStore.OpenFolder;
        if (!JobStore.IsComplete(folder))
            throw new ArgumentException("Incomplete job folder is refused.");

        using var connection = Connect(folder);
        using var transaction = connection.BeginTransaction();
        if (!JobSqlite.TableExists(connection, transaction, "Page"))
            throw new InvalidOperationException("Page is not stored.");

        var current = FindRotation(connection, transaction, pageId);
        if (current is null)
            throw new InvalidOperationException("Page is not stored.");

        var rotation = Quarter(current.Value + deltaDegrees);
        var updated = connection.Execute(
            """
            UPDATE Page
            SET Rotation = @rotation
            WHERE Id = @pageId
            """,
            new { rotation, pageId },
            transaction);
        if (updated != 1)
            throw new InvalidOperationException("Page was not stored.");

        transaction.Commit();
        return rotation;
    }

    private static int? FindRotation(SqliteConnection connection, SqliteTransaction transaction, string pageId)
    {
        var row = connection.QuerySingleOrDefault<RotationRow>(
            "SELECT Rotation FROM Page WHERE Id = @pageId",
            new { pageId },
            transaction);
        if (row is null)
            return null;

        return Quarter(row.Rotation);
    }

    private static int Quarter(long degrees)
    {
        var rotation = degrees % 360;
        if (rotation < 0)
            rotation += 360;

        if (rotation == 90 || rotation == 180 || rotation == 270)
            return (int)rotation;

        return 0;
    }

    private sealed class RotationRow
    {
        public long Rotation { get; set; }
    }
}
