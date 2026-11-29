using Dapper;

namespace Workbench.Data;

public partial class JobStore
{
    public IReadOnlyList<string> PageIds()
    {
        if (_held is null)
            throw new InvalidOperationException("A job is not open.");

        JobSqlite.RequireColumns(
            _held,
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

        return _held.Query<string>("SELECT Id FROM Page ORDER BY SortOrder, Id").ToList();
    }
}
