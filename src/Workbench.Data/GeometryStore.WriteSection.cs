using Dapper;
using Workbench.Domain;

namespace Workbench.Data;

public partial class GeometryStore
{
    public void WriteSection(GeometryInstance instance, GeometrySection section, double? pageScale)
    {
        using var connection = Open();
        RequireSchema(connection);
        using var transaction = connection.BeginTransaction();

        var length = pageScale is double feetPerPaperInch
            ? GeometryLength.Feet(section, feetPerPaperInch)
            : 0;

        connection.Execute(
            """
            INSERT INTO GeometrySection (InstanceId, PageId, Length, Closed)
            VALUES (@InstanceId, @PageId, @Length, @Closed)
            """,
            new
            {
                InstanceId = instance.Id,
                section.PageId,
                Length = length,
                Closed = section.Closed ? 1 : 0
            },
            transaction);
        var sectionId = connection.ExecuteScalar<long>(
            "SELECT last_insert_rowid()",
            transaction: transaction);

        for (var i = 0; i < section.Points.Count; i++)
        {
            var point = section.Points[i];
            connection.Execute(
                """
                INSERT INTO GeometryPoint (SectionId, Ordinal, X, Y)
                VALUES (@SectionId, @Ordinal, @X, @Y)
                """,
                new
                {
                    SectionId = sectionId,
                    point.Ordinal,
                    point.X,
                    point.Y
                },
                transaction);
            section.Points[i] = point with { SectionId = sectionId };
        }

        for (var i = 0; i < section.EdgeFlags.Count; i++)
        {
            var flag = section.EdgeFlags[i];
            connection.Execute(
                """
                INSERT INTO GeometryEdgeFlag (SectionId, Ordinal, Flag)
                VALUES (@SectionId, @Ordinal, @Flag)
                """,
                new
                {
                    SectionId = sectionId,
                    flag.Ordinal,
                    Flag = flag.Flag ? 1 : 0
                },
                transaction);
            section.EdgeFlags[i] = flag with { SectionId = sectionId };
        }

        transaction.Commit();
        section.Id = sectionId;
        section.InstanceId = instance.Id;
        section.Length = length;
    }
}
