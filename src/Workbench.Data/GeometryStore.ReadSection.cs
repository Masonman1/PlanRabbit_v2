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
                "SELECT SectionId, Ordinal, X, Y FROM GeometryPoint WHERE SectionId = @id ORDER BY Ordinal",
                new { id });
            foreach (var point in points)
                section.Points.Add(new GeometryPoint(point.SectionId, point.Ordinal, point.X, point.Y));
        }

        if (JobSqlite.TableExists(connection, "GeometryEdgeFlag"))
        {
            var flags = connection.Query<FlagRow>(
                "SELECT SectionId, Ordinal, Flag FROM GeometryEdgeFlag WHERE SectionId = @id ORDER BY Ordinal",
                new { id });
            foreach (var flag in flags)
                section.EdgeFlags.Add(new GeometryEdgeFlag(flag.SectionId, flag.Ordinal, flag.Flag != 0));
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
        public long SectionId { get; set; }

        public int Ordinal { get; set; }

        public double X { get; set; }

        public double Y { get; set; }
    }

    private sealed class FlagRow
    {
        public long SectionId { get; set; }

        public int Ordinal { get; set; }

        public long Flag { get; set; }
    }
}
