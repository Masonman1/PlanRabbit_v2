using Dapper;

namespace Workbench.Data;

public partial class PageStore
{
    public IReadOnlyList<PageRenameRow> ListFor(string? folder)
    {
        using var connection = JobSqlite.OpenJob(folder);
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
}
