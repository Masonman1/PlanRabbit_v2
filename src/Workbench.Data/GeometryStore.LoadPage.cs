using Dapper;
using Workbench.Domain;

namespace Workbench.Data;

public partial class GeometryStore
{
    private readonly string _databasePath;

    public GeometryStore(string databasePath)
    {
        _databasePath = databasePath;
    }

    public IReadOnlyList<GeometrySection> LoadPage(string pageId)
    {
        using var connection = Open();
        if (!JobSqlite.TableExists(connection, "GeometrySection"))
            return new List<GeometrySection>();

        var ids = connection.Query<long>(
            "SELECT Id FROM GeometrySection WHERE PageId = @pageId ORDER BY Id",
            new { pageId });

        var sections = new List<GeometrySection>();
        foreach (var id in ids)
            sections.Add(ReadSection(connection, id));

        return sections;
    }
}
