using System.Globalization;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public sealed class LayerPropertyRecord
{
    public string PropertyKey { get; set; } = "";

    public string ValueType { get; set; } = "";

    public string Group { get; set; } = "";

    public string Formula { get; set; } = "";

    public int Input { get; set; }

    public string InputCondition { get; set; } = "";

    public string Units { get; set; } = "";

    public int OrderIndex { get; set; }

    public bool Locked { get; set; }

    public string FormPlacement { get; set; } = "";
}

public partial class AppCatalog
{
    private static void EnsureLayers(SqliteConnection connection)
    {
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS PropertyLayer (
                Name TEXT NOT NULL PRIMARY KEY,
                SortOrder INTEGER NOT NULL,
                Locked INTEGER NOT NULL
            )
            """);
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS LayerProperty (
                Layer TEXT NOT NULL,
                PropertyKey TEXT NOT NULL,
                ValueType TEXT NOT NULL,
                "Group" TEXT NOT NULL,
                Formula TEXT NOT NULL,
                Input INTEGER NOT NULL,
                InputCondition TEXT NOT NULL,
                Units TEXT NOT NULL,
                OrderIndex INTEGER NOT NULL,
                Locked INTEGER NOT NULL,
                FormPlacement TEXT NOT NULL,
                PRIMARY KEY (Layer, PropertyKey),
                FOREIGN KEY (Layer) REFERENCES PropertyLayer (Name)
            )
            """);
        using var transaction = connection.BeginTransaction();
        foreach (var layer in new[]
        {
            new { Name = "Base", SortOrder = 0 },
            new { Name = "Takeoff", SortOrder = 1 },
            new { Name = "Linear", SortOrder = 2 },
            new { Name = "Area", SortOrder = 3 },
            new { Name = "Count", SortOrder = 4 },
            new { Name = "Assembly", SortOrder = 5 },
            new { Name = "Item", SortOrder = 6 },
            new { Name = "Job", SortOrder = 7 }
        })
        {
            connection.Execute(
                """
                INSERT INTO PropertyLayer (Name, SortOrder, Locked)
                SELECT @Name, @SortOrder, 1
                WHERE NOT EXISTS (
                    SELECT 1 FROM PropertyLayer WHERE Name = @Name
                )
                """,
                layer,
                transaction);
        }

        transaction.Commit();
    }

    public IReadOnlyList<LayerPropertyRecord> ReadLayerProperties(string layer)
    {
        var name = layer ?? "";
        if (name.Length == 0)
            return Array.Empty<LayerPropertyRecord>();

        using var connection = Open();
        var rows = connection.Query<LayerPropertyStored>(
            """
            SELECT PropertyKey,
                   ValueType,
                   "Group" AS PropertyGroup,
                   Formula,
                   Input,
                   InputCondition,
                   Units,
                   OrderIndex,
                   Locked,
                   FormPlacement
            FROM LayerProperty
            WHERE Layer = @Layer
            ORDER BY OrderIndex, PropertyKey
            """,
            new { Layer = name });
        var records = new List<LayerPropertyRecord>();
        foreach (var row in rows)
            records.Add(MapLayerProperty(row));

        return records;
    }

    public string? AddLayerProperty(string layer)
    {
        var name = layer ?? "";
        if (name.Length == 0)
            return null;

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var keys = connection.Query<string>(
            "SELECT PropertyKey FROM LayerProperty WHERE Layer = @Layer",
            new { Layer = name },
            transaction).ToHashSet(StringComparer.Ordinal);
        var key = NextBlankKey(keys);
        var inserted = connection.Execute(
            """
            INSERT INTO LayerProperty (
                Layer, PropertyKey, ValueType, "Group", Formula, Input,
                InputCondition, Units, OrderIndex, Locked, FormPlacement)
            SELECT @Layer, @PropertyKey, '', '', '', 0, '', '', 0, 0, ''
            WHERE EXISTS (
                SELECT 1 FROM PropertyLayer WHERE Name = @Layer
            )
            AND NOT EXISTS (
                SELECT 1 FROM LayerProperty
                WHERE Layer = @Layer AND PropertyKey = @PropertyKey
            )
            """,
            new { Layer = name, PropertyKey = key },
            transaction);
        transaction.Commit();
        return inserted == 1 ? key : null;
    }

    public bool WriteLayerProperty(string layer, string propertyKey, LayerPropertyRecord row)
    {
        if (row is null)
            return false;

        var name = layer ?? "";
        var current = propertyKey ?? "";
        var next = row.PropertyKey ?? "";
        if (name.Length == 0)
            return false;

        var renamed = !string.Equals(current, next, StringComparison.Ordinal);
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var locked = connection.QuerySingleOrDefault<long?>(
            """
            SELECT Locked
            FROM LayerProperty
            WHERE Layer = @Layer AND PropertyKey = @PropertyKey
            """,
            new { Layer = name, PropertyKey = current },
            transaction);
        if (locked is null)
        {
            transaction.Commit();
            return false;
        }

        if (renamed)
        {
            if (locked.Value != 0)
            {
                transaction.Commit();
                return false;
            }

            var taken = connection.ExecuteScalar<long>(
                """
                SELECT COUNT(*)
                FROM LayerProperty
                WHERE Layer = @Layer AND PropertyKey = @Next
                """,
                new { Layer = name, Next = next },
                transaction);
            if (taken != 0)
            {
                transaction.Commit();
                return false;
            }
        }

        var updated = connection.Execute(
            """
            UPDATE LayerProperty
            SET PropertyKey = @Next,
                ValueType = @ValueType,
                "Group" = @Group,
                Formula = @Formula,
                Input = @Input,
                InputCondition = @InputCondition,
                Units = @Units,
                OrderIndex = @OrderIndex,
                Locked = @Locked,
                FormPlacement = @FormPlacement
            WHERE Layer = @Layer
              AND PropertyKey = @PropertyKey
              AND (@Renamed = 0 OR Locked = 0)
            """,
            new
            {
                Layer = name,
                PropertyKey = current,
                Next = next,
                ValueType = row.ValueType ?? "",
                Group = row.Group ?? "",
                Formula = row.Formula ?? "",
                Input = row.Input,
                InputCondition = row.InputCondition ?? "",
                Units = row.Units ?? "",
                OrderIndex = row.OrderIndex,
                Locked = row.Locked ? 1 : 0,
                FormPlacement = row.FormPlacement ?? "",
                Renamed = renamed ? 1 : 0
            },
            transaction);
        transaction.Commit();
        return updated == 1;
    }

    public bool DeleteLayerProperty(string layer, string propertyKey)
    {
        var name = layer ?? "";
        if (name.Length == 0)
            return false;

        using var connection = Open();
        var deleted = connection.Execute(
            """
            DELETE FROM LayerProperty
            WHERE Layer = @Layer AND PropertyKey = @PropertyKey AND Locked = 0
            """,
            new { Layer = name, PropertyKey = propertyKey ?? "" });
        return deleted == 1;
    }

    public bool ImportLayerProperties(IReadOnlyList<(string Layer, LayerPropertyRecord Row)> rows)
    {
        if (rows is null)
            return false;

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        foreach (var (layer, row) in rows)
        {
            if (row is null)
                continue;

            var name = layer ?? "";
            var key = row.PropertyKey ?? "";
            if (name.Length == 0)
                continue;

            connection.Execute(
                """
                INSERT INTO LayerProperty (
                    Layer, PropertyKey, ValueType, "Group", Formula, Input,
                    InputCondition, Units, OrderIndex, Locked, FormPlacement)
                SELECT @Layer, @PropertyKey, @ValueType, @Group, @Formula, @Input,
                       @InputCondition, @Units, @OrderIndex, 0, ''
                WHERE EXISTS (
                    SELECT 1 FROM PropertyLayer WHERE Name = @Layer
                )
                ON CONFLICT(Layer, PropertyKey) DO UPDATE SET
                    ValueType = excluded.ValueType,
                    "Group" = excluded."Group",
                    Formula = excluded.Formula,
                    Input = excluded.Input,
                    InputCondition = excluded.InputCondition,
                    Units = excluded.Units,
                    OrderIndex = excluded.OrderIndex,
                    Locked = 0,
                    FormPlacement = ''
                """,
                new
                {
                    Layer = name,
                    PropertyKey = key,
                    ValueType = row.ValueType ?? "",
                    Group = row.Group ?? "",
                    Formula = row.Formula ?? "",
                    Input = row.Input,
                    InputCondition = row.InputCondition ?? "",
                    Units = row.Units ?? "",
                    OrderIndex = row.OrderIndex
                },
                transaction);
        }

        transaction.Commit();
        return true;
    }

    private static string NextBlankKey(HashSet<string> keys)
    {
        if (!keys.Contains(""))
            return "";

        var index = 1;
        while (true)
        {
            var key = index.ToString(CultureInfo.InvariantCulture);
            if (!keys.Contains(key))
                return key;

            index++;
        }
    }

    private static LayerPropertyRecord MapLayerProperty(LayerPropertyStored row)
    {
        return new LayerPropertyRecord
        {
            PropertyKey = row.PropertyKey ?? "",
            ValueType = row.ValueType ?? "",
            Group = row.PropertyGroup ?? "",
            Formula = row.Formula ?? "",
            Input = ToLayerInt(row.Input),
            InputCondition = row.InputCondition ?? "",
            Units = row.Units ?? "",
            OrderIndex = ToLayerInt(row.OrderIndex),
            Locked = row.Locked != 0,
            FormPlacement = row.FormPlacement ?? ""
        };
    }

    private static int ToLayerInt(long value)
    {
        if (value > int.MaxValue)
            return int.MaxValue;

        if (value < int.MinValue)
            return int.MinValue;

        return (int)value;
    }

    private sealed class LayerPropertyStored
    {
        public string? PropertyKey { get; set; }

        public string? ValueType { get; set; }

        public string? PropertyGroup { get; set; }

        public string? Formula { get; set; }

        public long Input { get; set; }

        public string? InputCondition { get; set; }

        public string? Units { get; set; }

        public long OrderIndex { get; set; }

        public long Locked { get; set; }

        public string? FormPlacement { get; set; }
    }
}
