using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class PageStore
{
    public int RotationOf(string pageId)
    {
        return RotationOfFor(JobStore.CurrentFolder, pageId);
    }

    public int RotationOfFor(string? folder, string pageId)
    {
        var path = JobStore.FolderOf(folder);
        if (string.IsNullOrEmpty(pageId) || string.IsNullOrEmpty(path))
            return 0;

        if (!JobStore.IsComplete(path))
            return 0;

        using var connection = Connect(path);
        using var transaction = connection.BeginTransaction();
        RequirePage(connection, transaction);

        var rotation = FindRotation(connection, transaction, pageId);
        transaction.Commit();
        return rotation ?? 0;
    }

    // Writes Page.Rotation only. The TIFF file and geometry points stay as stored.
    public int Rotate(string pageId, int deltaDegrees)
    {
        return RotateFor(JobStore.CurrentFolder, pageId, deltaDegrees);
    }

    public int RotateFor(string? folder, string pageId, int deltaDegrees)
    {
        var path = JobStore.FolderOf(folder);
        if (string.IsNullOrEmpty(path))
            throw new InvalidOperationException("A job is not open.");

        if (string.IsNullOrEmpty(pageId))
            throw new ArgumentException("A page is required.");

        if (!JobStore.IsComplete(path))
            throw new ArgumentException("Incomplete job folder is refused.");

        using var connection = Connect(path);
        using var transaction = connection.BeginTransaction();
        RequirePage(connection, transaction);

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
