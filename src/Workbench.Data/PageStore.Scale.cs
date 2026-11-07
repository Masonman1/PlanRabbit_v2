using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class PageStore
{
    public bool TryScale(string pageId, out double feetPerPaperInch, out string caption)
    {
        feetPerPaperInch = 0;
        caption = "";
        if (string.IsNullOrEmpty(pageId) || !JobStore.IsOpen || string.IsNullOrEmpty(JobStore.OpenFolder))
            return false;

        var folder = JobStore.OpenFolder;
        if (!JobStore.IsComplete(folder))
            return false;

        using var connection = Connect(folder);
        using var transaction = connection.BeginTransaction();
        if (!JobSqlite.TableExists(connection, transaction, "PageScale"))
        {
            transaction.Commit();
            return false;
        }

        var row = connection.QuerySingleOrDefault<ScaleRow>(
            """
            SELECT FeetPerPaperInch, IFNULL(Caption, '') AS Caption
            FROM PageScale
            WHERE PageId = @pageId
            """,
            new { pageId },
            transaction);
        transaction.Commit();
        // Zero is no scale. A missing row is unscaled.
        if (row is null || !double.IsFinite(row.FeetPerPaperInch) || row.FeetPerPaperInch <= 0)
            return false;

        feetPerPaperInch = row.FeetPerPaperInch;
        caption = row.Caption ?? "";
        return true;
    }

    // Writes PageScale only. Rotation, level, and the TIFF stay as stored.
    public void Scale(string pageId, double feetPerPaperInch, string caption)
    {
        if (!JobStore.IsOpen || string.IsNullOrEmpty(JobStore.OpenFolder))
            throw new InvalidOperationException("A job is not open.");

        if (string.IsNullOrEmpty(pageId))
            throw new ArgumentException("A page is required.");

        if (!double.IsFinite(feetPerPaperInch))
            throw new ArgumentException("Scale rate is not finite.");

        var folder = JobStore.OpenFolder;
        if (!JobStore.IsComplete(folder))
            throw new ArgumentException("Incomplete job folder is refused.");

        using var connection = Connect(folder);
        using var transaction = connection.BeginTransaction();
        if (!JobSqlite.TableExists(connection, transaction, "Page"))
            throw new InvalidOperationException("Page is not stored.");

        var count = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM Page WHERE Id = @pageId",
            new { pageId },
            transaction);
        if (count != 1)
            throw new InvalidOperationException("Page is not stored.");

        EnsureScaleTable(connection, transaction);
        connection.Execute(
            """
            INSERT INTO PageScale (PageId, FeetPerPaperInch, Caption)
            VALUES (@pageId, @feetPerPaperInch, @caption)
            ON CONFLICT(PageId) DO UPDATE SET
                FeetPerPaperInch = excluded.FeetPerPaperInch,
                Caption = excluded.Caption
            """,
            new { pageId, feetPerPaperInch, caption = caption ?? "" },
            transaction);
        transaction.Commit();
    }

    private static void EnsureScaleTable(SqliteConnection connection, SqliteTransaction transaction)
    {
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS PageScale (
                PageId TEXT NOT NULL PRIMARY KEY,
                FeetPerPaperInch REAL NOT NULL,
                Caption TEXT NOT NULL,
                FOREIGN KEY (PageId) REFERENCES Page (Id)
            )
            """,
            transaction: transaction);
    }

    private sealed class ScaleRow
    {
        public double FeetPerPaperInch { get; set; }

        public string Caption { get; set; } = "";
    }
}
