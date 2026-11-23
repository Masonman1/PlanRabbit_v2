using Dapper;
using Workbench.Domain;

namespace Workbench.Data;

public partial class GeometryStore
{
    public void WriteInstance(GeometryInstance instance)
    {
        if (instance is null || string.IsNullOrEmpty(instance.Id))
            return;

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        EnsureInstancePage(connection, transaction);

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
            var rows = new AppCatalog().ReadToolProperties(instance.ToolId);
            if (instance.Bag is not null)
                instance.Bag.Values.Clear();

            foreach (var row in rows)
            {
                if (row is null)
                    continue;

                var label = row.Label ?? "";
                var value = row.Formula ?? "";
                if (instance.Bag is not null)
                    instance.Bag.Values[label] = value;

                connection.Execute(
                    """
                    INSERT INTO GeometryBag (InstanceId, PropertyKey, Value)
                    VALUES (@InstanceId, @PropertyKey, @Value)
                    """,
                    new
                    {
                        InstanceId = instance.Id,
                        PropertyKey = label,
                        Value = value
                    },
                    transaction);
            }
        }
        else
        {
            var updated = connection.Execute(
                """
                UPDATE GeometryInstance
                SET Name = @Name, Color = @Color
                WHERE Id = @Id
                """,
                new
                {
                    instance.Id,
                    instance.Name,
                    instance.Color
                },
                transaction);
            if (updated != 1)
                throw new InvalidOperationException("Instance is not stored.");

            if (instance.Bag is not null)
            {
                foreach (var entry in instance.Bag.Values)
                {
                    connection.Execute(
                        """
                        INSERT INTO GeometryBag (InstanceId, PropertyKey, Value)
                        VALUES (@InstanceId, @PropertyKey, @Value)
                        ON CONFLICT(InstanceId, PropertyKey) DO UPDATE SET Value = excluded.Value
                        """,
                        new
                        {
                            InstanceId = instance.Id,
                            PropertyKey = entry.Key,
                            Value = entry.Value ?? ""
                        },
                        transaction);
                }
            }
        }

        transaction.Commit();
    }

    internal void UpdateBagLabel(string label, string formula)
    {
        if (label is null)
            return;

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        connection.Execute(
            """
            UPDATE GeometryBag
            SET Value = @Value
            WHERE PropertyKey = @PropertyKey
            """,
            new { PropertyKey = label, Value = formula ?? "" },
            transaction);
        transaction.Commit();
    }

    internal void RenameBagLabel(string previous, string label, string formula)
    {
        if (previous is null || label is null)
            return;

        if (string.Equals(previous, label, StringComparison.Ordinal))
        {
            UpdateBagLabel(label, formula);
            return;
        }

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var ids = connection.Query<string>(
            "SELECT InstanceId FROM GeometryBag WHERE PropertyKey = @Previous",
            new { Previous = previous },
            transaction).ToList();
        foreach (var id in ids)
        {
            connection.Execute(
                """
                DELETE FROM GeometryBag
                WHERE InstanceId = @InstanceId AND PropertyKey = @Label
                """,
                new { InstanceId = id, Label = label },
                transaction);
        }

        connection.Execute(
            """
            UPDATE GeometryBag
            SET PropertyKey = @Label, Value = @Value
            WHERE PropertyKey = @Previous
            """,
            new { Label = label, Value = formula ?? "", Previous = previous },
            transaction);
        transaction.Commit();
    }

    internal void DeleteBagLabel(string label)
    {
        if (string.IsNullOrEmpty(label))
            return;

        using var connection = Open();
        connection.Execute(
            "DELETE FROM GeometryBag WHERE PropertyKey = @PropertyKey",
            new { PropertyKey = label });
    }
}
