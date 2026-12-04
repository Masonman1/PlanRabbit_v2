using Dapper;
using Workbench.Domain;

namespace Workbench.Data;

public partial class GeometryStore
{
    public void WriteInstance(GeometryInstance instance, string name, string color, AppCatalog catalog)
    {
        if (instance is null || string.IsNullOrEmpty(instance.Id))
            return;

        if (catalog is null)
            throw new ArgumentNullException(nameof(catalog));

        using var connection = Open();
        RequireSchema(connection);
        using var transaction = connection.BeginTransaction();
        EnsureInstancePage(connection, transaction);

        var instanceCount = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM GeometryInstance WHERE Id = @Id",
            new { instance.Id },
            transaction);
        if (instanceCount != 0)
        {
            transaction.Commit();
            return;
        }

        connection.Execute(
            """
            INSERT INTO GeometryInstance (Id, ToolId, Type)
            VALUES (@Id, @ToolId, @Type)
            """,
            new
            {
                instance.Id,
                instance.ToolId,
                instance.Type
            },
            transaction);
        var custom = catalog.CustomToolBag(instance.ToolId);
        var rows = custom
            ? catalog.ReadToolProperties(instance.ToolId)
            : catalog.ReadTypeProperties(instance.Type);

        foreach (var row in rows)
        {
            if (row is null)
                continue;

            var label = row.Label ?? "";
            if (label.Length == 0 || SystemPrimitive(label))
                continue;

            connection.Execute(
                """
                INSERT INTO GeometryBag (
                    InstanceId, Label, Formula, InputUnits, Units, Locked, Input, AdvancedGroup, Result, OrderIndex)
                VALUES (
                    @InstanceId, @Label, @Formula, @InputUnits, @Units, @Locked, @Input, @AdvancedGroup, '', @OrderIndex)
                """,
                new
                {
                    InstanceId = instance.Id,
                    Label = label,
                    Formula = row.Formula ?? "",
                    InputUnits = row.InputUnits ?? "",
                    Units = row.Units ?? "",
                    Locked = row.Locked ? 1 : 0,
                    Input = row.Input,
                    AdvancedGroup = row.AdvancedGroup ?? "",
                    OrderIndex = row.OrderIndex
                },
                transaction);
        }

        UpsertBagRow(connection, transaction, instance.Id, AppCatalog.ScaffoldName, name ?? "");
        UpsertBagRow(connection, transaction, instance.Id, AppCatalog.ScaffoldColor, color ?? "");
        transaction.Commit();
    }
}
