using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class JobStore
{
    public IReadOnlyList<string> PageIds()
    {
        return PageIds(_holder.Connection);
    }

    public IReadOnlyList<string> PageIds(SqliteConnection? held)
    {
        if (held is null)
            throw new InvalidOperationException("A job is not open.");

        JobSqlite.RequireColumns(
            held,
            null,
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

        return held.Query<string>("SELECT Id FROM Page ORDER BY SortOrder, Id").ToList();
    }
}
