using Dapper;
using Workbench.Domain;

namespace Workbench.Data;

public partial class GeometryStore
{
    public IReadOnlyList<PropertyRecord> ReadInstanceSeed(GeometryInstance instance, AppCatalog catalog)
    {
        if (instance is null || string.IsNullOrEmpty(instance.Id))
            return Array.Empty<PropertyRecord>();

        if (catalog is null)
            throw new ArgumentNullException(nameof(catalog));

        var custom = catalog.CustomToolBag(instance.ToolId);
        var source = custom
            ? catalog.ReadToolProperties(instance.ToolId)
            : catalog.ReadTypeProperties(instance.Type);
        var rows = new List<PropertyRecord>();
        foreach (var row in source)
        {
            if (row is null)
                continue;

            var label = row.Label ?? "";
            if (label.Length == 0 || SystemPrimitive(label))
                continue;

            rows.Add(row);
        }

        return rows;
    }

    public void WriteInstance(GeometryInstance instance, string name, string color, IReadOnlyList<PropertyRecord> rows)
    {
        if (instance is null || string.IsNullOrEmpty(instance.Id))
            return;

        if (rows is null)
            throw new ArgumentNullException(nameof(rows));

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

    private static readonly string[] SystemPrimitives =
    {
        "!LinearTotal",
        "!PointCount",
        "!SegmentCount"
    };

    private static bool SystemPrimitive(string label)
    {
        foreach (var name in SystemPrimitives)
        {
            if (string.Equals(name, label, StringComparison.Ordinal))
                return true;
        }

        return false;
    }
}
