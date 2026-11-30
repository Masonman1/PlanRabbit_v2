using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class PageStore
{
    public double LevelOf(string pageId)
    {
        return LevelOfFor(JobStore.CurrentFolder, pageId);
    }

    public double LevelOfFor(string? folder, string pageId)
    {
        var path = JobStore.FolderOf(folder);
        if (string.IsNullOrEmpty(pageId) || string.IsNullOrEmpty(path))
            return 0;

        if (!JobStore.IsComplete(path))
            return 0;

        using var connection = Connect(path);
        using var transaction = connection.BeginTransaction();
        RequirePage(connection, transaction);
        var level = FindLevel(connection, transaction, pageId);
        transaction.Commit();
        return level ?? 0;
    }

    // Writes Page.LevelDegrees only. Rotation, the TIFF file, and geometry points stay as stored.
    public double Level(string pageId, double degrees)
    {
        return LevelFor(JobStore.CurrentFolder, pageId, degrees);
    }

    public double LevelFor(string? folder, string pageId, double degrees)
    {
        var path = JobStore.FolderOf(folder);
        if (string.IsNullOrEmpty(path))
            throw new InvalidOperationException("A job is not open.");

        if (string.IsNullOrEmpty(pageId))
            throw new ArgumentException("A page is required.");

        if (!double.IsFinite(degrees))
            throw new ArgumentException("Level angle is not finite.");

        if (!JobStore.IsComplete(path))
            throw new ArgumentException("Incomplete job folder is refused.");

        using var connection = Connect(path);
        using var transaction = connection.BeginTransaction();
        RequirePage(connection, transaction);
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

    private static void RequirePage(SqliteConnection connection, SqliteTransaction transaction)
    {
        JobSqlite.RequireColumns(
            connection,
            transaction,
            "Page",
            "Id",
            "SortOrder",
            "Title",
            "FilePath",
            "Dpi",
            "SourcePath",
            "SourcePageIndex",
            "PixelWidth",
            "PixelHeight",
            "Photometric",
            "Rotation",
            "WidthInches",
            "HeightInches",
            "LevelDegrees");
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
