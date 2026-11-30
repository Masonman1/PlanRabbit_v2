using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class PageStore
{
    public IReadOnlyList<PageRenameRow> List()
    {
        return ListFor(JobStore.CurrentFolder);
    }

    public IReadOnlyList<PageRenameRow> ListFor(string? folder)
    {
        using var connection = OpenList(folder);
        using var transaction = connection.BeginTransaction();
        RequirePage(connection, transaction);

        var rows = connection.Query<PageRenameRow>(
            """
            SELECT Id,
                   SortOrder,
                   IFNULL(Title, '') AS Title,
                   IFNULL(FilePath, '') AS FilePath,
                   PixelWidth,
                   PixelHeight
            FROM Page
            ORDER BY SortOrder, Id
            """,
            transaction: transaction).AsList();
        transaction.Commit();
        return rows;
    }

    private static SqliteConnection OpenList(string? folder)
    {
        var path = JobStore.FolderOf(folder);
        if (string.IsNullOrEmpty(path))
            throw new InvalidOperationException("A job is not open.");

        if (!JobStore.IsComplete(path))
            throw new ArgumentException("Incomplete job folder is refused.");

        return JobSqlite.Open(path, SqliteOpenMode.ReadWrite);
    }
}
