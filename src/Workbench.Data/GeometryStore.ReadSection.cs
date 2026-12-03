using Dapper;
using Microsoft.Data.Sqlite;
using Workbench.Domain;

namespace Workbench.Data;

public partial class GeometryStore
{
    private static GeometrySection ReadSection(SqliteConnection connection, long id)
    {
        var row = connection.QuerySingle<SectionRow>(
            "SELECT Id, InstanceId, PageId, Length, Closed FROM GeometrySection WHERE Id = @id",
            new { id });
        var section = new GeometrySection
        {
            Id = row.Id,
            InstanceId = row.InstanceId ?? "",
            PageId = row.PageId,
            Length = row.Length,
            Closed = row.Closed != 0
        };

        if (JobSqlite.TableExists(connection, "GeometryPoint"))
        {
            var points = connection.Query<PointRow>(
                "SELECT X, Y FROM GeometryPoint WHERE SectionId = @id ORDER BY Ordinal",
                new { id });
            foreach (var point in points)
                section.Points.Add(new GeometryPoint(point.X, point.Y));
        }

        if (JobSqlite.TableExists(connection, "GeometryEdgeFlag"))
        {
            var flags = connection.Query<int>(
                "SELECT Flag FROM GeometryEdgeFlag WHERE SectionId = @id ORDER BY Ordinal",
                new { id });
            foreach (var flag in flags)
                section.EdgeFlags.Add(flag != 0);
        }

        return section;
    }

    private sealed class SectionRow
    {
        public long Id { get; set; }

        public string InstanceId { get; set; } = "";

        public string PageId { get; set; } = "";

        public double Length { get; set; }

        public long Closed { get; set; }
    }

    private sealed class PointRow
    {
        public double X { get; set; }

        public double Y { get; set; }
    }
}
