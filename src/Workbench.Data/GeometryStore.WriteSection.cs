using Dapper;
using Workbench.Domain;

namespace Workbench.Data;

public partial class GeometryStore
{
    public void WriteSection(GeometryInstance instance, GeometrySection section, double? pageScale)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();

        var sectionCount = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM GeometrySection WHERE InstanceId = @Id",
            new { instance.Id },
            transaction);

        if (sectionCount == 0)
        {
            var instanceCount = connection.ExecuteScalar<long>(
                "SELECT COUNT(*) FROM GeometryInstance WHERE Id = @Id",
                new { instance.Id },
                transaction);
            if (instanceCount == 0)
            {
                connection.Execute(
                    """
                    INSERT INTO GeometryInstance (Id, ToolId, Name, Color, Type)
                    VALUES (@Id, @ToolId, @Name, @Color, @Type)
                    """,
                    new
                    {
                        instance.Id,
                        instance.ToolId,
                        instance.Name,
                        instance.Color,
                        instance.Type
                    },
                    transaction);
            }

            var bagCount = connection.ExecuteScalar<long>(
                "SELECT COUNT(*) FROM GeometryBag WHERE InstanceId = @Id",
                new { instance.Id },
                transaction);
            if (bagCount == 0)
            {
                foreach (var entry in instance.Bag.Values)
                {
                    connection.Execute(
                        """
                        INSERT INTO GeometryBag (InstanceId, PropertyKey, Value)
                        VALUES (@InstanceId, @PropertyKey, @Value)
                        """,
                        new
                        {
                            InstanceId = instance.Id,
                            PropertyKey = entry.Key,
                            Value = entry.Value
                        },
                        transaction);
                }
            }
        }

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
                    Ordinal = i,
                    point.X,
                    point.Y
                },
                transaction);
        }

        for (var i = 0; i < section.EdgeFlags.Count; i++)
        {
            connection.Execute(
                """
                INSERT INTO GeometryEdgeFlag (SectionId, Ordinal, Flag)
                VALUES (@SectionId, @Ordinal, @Flag)
                """,
                new
                {
                    SectionId = sectionId,
                    Ordinal = i,
                    Flag = section.EdgeFlags[i] ? 1 : 0
                },
                transaction);
        }

        transaction.Commit();
        section.Length = length;
    }
}
