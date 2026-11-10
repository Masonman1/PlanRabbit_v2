using Dapper;
using Microsoft.Data.Sqlite;
using Workbench.Domain;

namespace Workbench.Data;

public partial class GeometryStore
{
    private static GeometrySection ReadSection(SqliteConnection connection, long id)
    {
        var row = connection.QuerySingle<SectionRow>(
            "SELECT PageId, Length, Closed FROM GeometrySection WHERE Id = @id",
            new { id });
        var section = new GeometrySection
        {
            PageId = row.PageId,
            Length = row.Length,
            Closed = row.Closed != 0
        };

        var points = connection.Query<PointRow>(
            "SELECT X, Y FROM GeometryPoint WHERE SectionId = @id ORDER BY Ordinal",
            new { id });
        foreach (var point in points)
            section.Points.Add(new GeometryPoint(point.X, point.Y));

        var flags = connection.Query<int>(
            "SELECT Flag FROM GeometryEdgeFlag WHERE SectionId = @id ORDER BY Ordinal",
            new { id });
        foreach (var flag in flags)
            section.EdgeFlags.Add(flag != 0);

        if (StoredFivePointBox(section))
        {
            section.Points.RemoveAt(4);
            section.Closed = true;
        }
        else if (section.Points.Count >= 2 && section.Points[0] == section.Points[section.Points.Count - 1])
            section.Closed = true;

        return section;
    }

    private static bool StoredFivePointBox(GeometrySection section)
    {
        var points = section.Points;
        if (points.Count != 5 || section.EdgeFlags.Count != 0)
            return false;

        var first = points[0];
        var opposite = points[2];
        if (first.X == opposite.X || first.Y == opposite.Y || first != points[4])
            return false;

        return points[1] == new GeometryPoint(opposite.X, first.Y)
            && points[3] == new GeometryPoint(first.X, opposite.Y);
    }

    private sealed class SectionRow
    {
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
