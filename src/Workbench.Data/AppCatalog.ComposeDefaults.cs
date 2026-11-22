using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class AppCatalog
{
    public bool ComposeDefaults()
    {
        var layers = new Dictionary<string, Dictionary<string, LayerPropertyRecord>>(StringComparer.Ordinal);
        foreach (var name in new[] { "Base", "Takeoff", "Linear", "Area", "Count", "Assembly", "Item", "Job" })
            layers[name] = ReadLayerMap(name);

        var linear = MergeLayers(layers["Base"], layers["Takeoff"], layers["Linear"]);
        var area = MergeLayers(layers["Base"], layers["Takeoff"], layers["Area"]);
        var count = MergeLayers(layers["Base"], layers["Takeoff"], layers["Count"]);
        var assembly = MergeLayers(layers["Base"], layers["Assembly"]);
        var item = MergeLayers(layers["Base"], layers["Item"]);
        var job = MergeLayers(layers["Base"], layers["Job"]);

        using var connection = Open();
        EnsureCategories(connection);
        using var transaction = connection.BeginTransaction();
        connection.Execute(
            """
            DELETE FROM PropertyField
            WHERE Key IN (SELECT PropertyKey FROM LayerProperty)
            """,
            transaction: transaction);
        connection.Execute(
            """
            DELETE FROM PropertyKey
            WHERE Key IN (SELECT PropertyKey FROM LayerProperty)
            """,
            transaction: transaction);
        connection.Execute(
            """
            DELETE FROM Definition
            WHERE Kind = 'all' AND Key IN (SELECT PropertyKey FROM LayerProperty)
            """,
            transaction: transaction);
        foreach (var pair in linear)
            WriteComposedProperty(connection, transaction, pair.Key, pair.Value);

        WriteComposedTool(connection, transaction, "linear", "linear", "Linear", linear);
        WriteComposedTool(connection, transaction, "area", "area", "Area", area);
        WriteComposedTool(connection, transaction, "count", "count", "Count", count);
        WriteComposedItem(connection, transaction, "assembly", assembly);
        WriteComposedItem(connection, transaction, "item", item);
        WriteComposedProject(connection, transaction, job);
        transaction.Commit();
        return true;
    }

    private Dictionary<string, LayerPropertyRecord> ReadLayerMap(string layer)
    {
        var map = new Dictionary<string, LayerPropertyRecord>(StringComparer.Ordinal);
        foreach (var row in ReadLayerProperties(layer))
        {
            var key = row.PropertyKey ?? "";
            if (key.Length == 0)
                continue;

            map[key] = row;
        }

        return map;
    }

    private static Dictionary<string, LayerPropertyRecord> MergeLayers(
        params Dictionary<string, LayerPropertyRecord>[] layers)
    {
        var merged = new Dictionary<string, LayerPropertyRecord>(StringComparer.Ordinal);
        foreach (var layer in layers)
        {
            foreach (var pair in layer)
                merged[pair.Key] = pair.Value;
        }

        return merged;
    }

    private static void WriteComposedProperty(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string key,
        LayerPropertyRecord row)
    {
        var category = CategoryName(row);
        connection.Execute(
            """
            INSERT INTO PropertyCategory (Name, Locked, SortOrder)
            SELECT @Name, 0, COALESCE((SELECT MAX(SortOrder) FROM PropertyCategory), -1) + 1
            WHERE NOT EXISTS (
                SELECT 1 FROM PropertyCategory WHERE Name = @Name
            )
            """,
            new { Name = category },
            transaction);
        connection.Execute(
            """
            INSERT INTO PropertyKey (Key, Label, ValueType, Unit)
            VALUES (@Key, @Label, @ValueType, @Unit)
            ON CONFLICT(Key) DO UPDATE SET
                Label = excluded.Label,
                ValueType = excluded.ValueType,
                Unit = excluded.Unit
            """,
            new
            {
                Key = key,
                Label = key,
                ValueType = row.ValueType ?? "",
                Unit = row.Units ?? ""
            },
            transaction);
        connection.Execute(
            """
            INSERT INTO PropertyField (Key, Category, Name, InputUnit, OutputUnit, Locked, JobLevel)
            VALUES (@Key, @Category, @Name, @InputUnit, @OutputUnit, @Locked, 0)
            ON CONFLICT(Key) DO UPDATE SET
                Category = excluded.Category,
                Name = excluded.Name,
                InputUnit = excluded.InputUnit,
                OutputUnit = excluded.OutputUnit,
                Locked = excluded.Locked,
                JobLevel = 0
            """,
            new
            {
                Key = key,
                Category = category,
                Name = key,
                InputUnit = row.Units ?? "",
                OutputUnit = row.Units ?? "",
                Locked = row.Locked ? 1 : 0
            },
            transaction);
        connection.Execute(
            """
            INSERT INTO Definition (Key, Kind, Expression)
            VALUES (@Key, 'all', @Expression)
            ON CONFLICT(Key, Kind) DO UPDATE SET
                Expression = excluded.Expression
            """,
            new { Key = key, Expression = row.Formula ?? "" },
            transaction);
    }

    private static void WriteComposedTool(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string id,
        string kind,
        string name,
        Dictionary<string, LayerPropertyRecord> rows)
    {
        connection.Execute(
            """
            INSERT INTO ToolTemplate (Id, Kind, Name, SourceId, IsDefault)
            VALUES (@Id, @Kind, @Name, '', 1)
            ON CONFLICT(Id) DO UPDATE SET
                Kind = excluded.Kind,
                Name = excluded.Name,
                IsDefault = 1
            """,
            new { Id = id, Kind = kind, Name = name },
            transaction);
        foreach (var pair in rows)
        {
            connection.Execute(
                """
                INSERT INTO ToolBag (ToolId, PropertyKey, Value)
                VALUES (@ToolId, @PropertyKey, @Value)
                ON CONFLICT(ToolId, PropertyKey) DO UPDATE SET
                    Value = excluded.Value
                """,
                new { ToolId = id, PropertyKey = pair.Key, Value = pair.Value.Formula ?? "" },
                transaction);
        }
    }

    private static void WriteComposedItem(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string id,
        Dictionary<string, LayerPropertyRecord> rows)
    {
        connection.Execute(
            """
            INSERT INTO ItemTemplate (Id)
            VALUES (@Id)
            ON CONFLICT(Id) DO NOTHING
            """,
            new { Id = id },
            transaction);
        foreach (var pair in rows)
        {
            connection.Execute(
                """
                INSERT INTO ItemTemplateBag (TemplateId, PropertyKey, Value)
                VALUES (@TemplateId, @PropertyKey, @Value)
                ON CONFLICT(TemplateId, PropertyKey) DO UPDATE SET
                    Value = excluded.Value
                """,
                new { TemplateId = id, PropertyKey = pair.Key, Value = pair.Value.Formula ?? "" },
                transaction);
        }
    }

    private static void WriteComposedProject(
        SqliteConnection connection,
        SqliteTransaction transaction,
        Dictionary<string, LayerPropertyRecord> rows)
    {
        foreach (var pair in rows)
        {
            connection.Execute(
                """
                INSERT INTO ProjectTemplate (Key, Value)
                VALUES (@Key, @Value)
                ON CONFLICT(Key) DO UPDATE SET
                    Value = excluded.Value
                """,
                new { Key = pair.Key, Value = pair.Value.Formula ?? "" },
                transaction);
        }
    }

    private static string CategoryName(LayerPropertyRecord row)
    {
        var group = (row.Group ?? "").Trim();
        return group.Length == 0 ? "Item" : group;
    }
}
