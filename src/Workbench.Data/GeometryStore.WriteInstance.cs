using Dapper;
using Microsoft.Data.Sqlite;
using Workbench.Domain;

namespace Workbench.Data;

public partial class GeometryStore
{
    public void WriteInstance(GeometryInstance instance, string name, string color)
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
        var catalog = new AppCatalog();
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

    public IReadOnlyList<PropertyRecord> ReadInstanceProperties(string instanceId)
    {
        var records = new List<PropertyRecord>();
        if (string.IsNullOrEmpty(instanceId))
            return records;

        using var connection = Open();
        var rows = connection.Query<BagStored>(
            """
            SELECT Label,
                   Formula,
                   InputUnits,
                   Units,
                   Locked,
                   Input,
                   AdvancedGroup,
                   OrderIndex
            FROM GeometryBag
            WHERE InstanceId = @InstanceId
            ORDER BY OrderIndex, Label
            """,
            new { InstanceId = instanceId });
        foreach (var row in rows)
            records.Add(MapBag(row));

        return records;
    }

    public int WriteInstanceOrder(string instanceId, IReadOnlyList<PropertyRecord> rows)
    {
        if (string.IsNullOrEmpty(instanceId) || rows is null || rows.Count == 0)
            return 0;

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var written = 0;
        foreach (var row in rows)
        {
            if (row is null || string.IsNullOrEmpty(row.Label))
            {
                transaction.Rollback();
                return 0;
            }

            var count = connection.Execute(
                """
                UPDATE GeometryBag
                SET OrderIndex = @OrderIndex
                WHERE InstanceId = @InstanceId AND Label = @Label
                """,
                new
                {
                    OrderIndex = row.OrderIndex,
                    InstanceId = instanceId,
                    Label = row.Label
                },
                transaction);
            if (count == 0)
            {
                transaction.Rollback();
                return 0;
            }

            written += count;
        }

        transaction.Commit();
        return written;
    }

    public PropertyRecord? ReadInstanceProperty(string instanceId, string label)
    {
        if (string.IsNullOrEmpty(instanceId) || string.IsNullOrEmpty(label))
            return null;

        using var connection = Open();
        var row = connection.QuerySingleOrDefault<BagStored>(
            """
            SELECT Label,
                   Formula,
                   InputUnits,
                   Units,
                   Locked,
                   Input,
                   AdvancedGroup,
                   OrderIndex
            FROM GeometryBag
            WHERE InstanceId = @InstanceId AND Label = @Label
            """,
            new { InstanceId = instanceId, Label = label });
        return row is null ? null : MapBag(row);
    }

    public IReadOnlyDictionary<string, string> ReadInstanceBag(string instanceId)
    {
        var pairs = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var row in ReadInstanceProperties(instanceId))
        {
            if (string.IsNullOrEmpty(row.Label))
                continue;

            pairs[row.Label] = row.Formula ?? "";
        }

        return pairs;
    }

    public string ReadBagValue(string instanceId, string key)
    {
        return ReadInstanceProperty(instanceId, key)?.Formula ?? "";
    }

    public int WriteBagColumn(string instanceId, PropertyRecord row, string column, string? previous = null)
    {
        if (string.IsNullOrEmpty(instanceId) || row is null)
            return 0;

        var key = string.IsNullOrEmpty(previous) ? (row.Label ?? "") : previous;
        if (key.Length == 0)
            return 0;

        using var connection = Open();
        switch (column)
        {
            case "Label":
                var label = (row.Label ?? "").Trim();
                if (label.Length == 0)
                    return 0;

                return connection.Execute(
                    """
                    UPDATE GeometryBag
                    SET Label = @Label
                    WHERE InstanceId = @InstanceId AND Label = @Key
                    """,
                    new
                    {
                        Label = label,
                        InstanceId = instanceId,
                        Key = key
                    });
            case "InputUnits":
                return connection.Execute(
                    """
                    UPDATE GeometryBag
                    SET InputUnits = @InputUnits
                    WHERE InstanceId = @InstanceId AND Label = @Label
                    """,
                    new
                    {
                        InputUnits = row.InputUnits ?? "",
                        InstanceId = instanceId,
                        Label = key
                    });
            case "Units":
                return connection.Execute(
                    """
                    UPDATE GeometryBag
                    SET Units = @Units
                    WHERE InstanceId = @InstanceId AND Label = @Label
                    """,
                    new
                    {
                        Units = row.Units ?? "",
                        InstanceId = instanceId,
                        Label = key
                    });
            case "Locked":
                return connection.Execute(
                    """
                    UPDATE GeometryBag
                    SET Locked = @Locked
                    WHERE InstanceId = @InstanceId AND Label = @Label
                    """,
                    new
                    {
                        Locked = row.Locked ? 1 : 0,
                        InstanceId = instanceId,
                        Label = key
                    });
            case "Input":
                return connection.Execute(
                    """
                    UPDATE GeometryBag
                    SET Input = @Input
                    WHERE InstanceId = @InstanceId AND Label = @Label
                    """,
                    new
                    {
                        Input = row.Input,
                        InstanceId = instanceId,
                        Label = key
                    });
            case "AdvancedGroup":
                return connection.Execute(
                    """
                    UPDATE GeometryBag
                    SET AdvancedGroup = @AdvancedGroup
                    WHERE InstanceId = @InstanceId AND Label = @Label
                    """,
                    new
                    {
                        AdvancedGroup = row.AdvancedGroup ?? "",
                        InstanceId = instanceId,
                        Label = key
                    });
            default:
                return 0;
        }
    }

    public int WriteFormulaResults(
        string instanceId,
        string label,
        string formula,
        IReadOnlyDictionary<string, string> results)
    {
        if (string.IsNullOrEmpty(instanceId) || string.IsNullOrEmpty(label))
            return 0;

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var written = connection.Execute(
            """
            UPDATE GeometryBag
            SET Formula = @Formula
            WHERE InstanceId = @InstanceId AND Label = @Label
            """,
            new
            {
                Formula = formula ?? "",
                InstanceId = instanceId,
                Label = label
            },
            transaction);
        if (written == 0)
        {
            transaction.Rollback();
            return 0;
        }

        if (results is not null)
        {
            foreach (var entry in results)
            {
                if (string.IsNullOrEmpty(entry.Key) || SystemPrimitive(entry.Key))
                    continue;

                connection.Execute(
                    """
                    UPDATE GeometryBag
                    SET Result = @Result
                    WHERE InstanceId = @InstanceId AND Label = @Label
                    """,
                    new
                    {
                        Result = entry.Value ?? "",
                        InstanceId = instanceId,
                        Label = entry.Key
                    },
                    transaction);
            }
        }

        transaction.Commit();
        return written;
    }

    public IReadOnlyDictionary<string, string> ReadBagResults(string instanceId)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        if (string.IsNullOrEmpty(instanceId))
            return map;

        using var connection = Open();
        var rows = connection.Query<BagResult>(
            """
            SELECT Label, Result
            FROM GeometryBag
            WHERE InstanceId = @InstanceId
            """,
            new { InstanceId = instanceId });
        foreach (var row in rows)
        {
            if (string.IsNullOrEmpty(row.Label))
                continue;

            map[row.Label] = row.Result ?? "";
        }

        return map;
    }

    public void WriteInstanceBag(string instanceId, IReadOnlyDictionary<string, string> values)
    {
        if (string.IsNullOrEmpty(instanceId) || values is null)
            return;

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        foreach (var entry in values)
        {
            if (string.IsNullOrEmpty(entry.Key) || entry.Key.StartsWith("!", StringComparison.Ordinal))
                continue;

            UpsertBagRow(connection, transaction, instanceId, entry.Key, entry.Value ?? "");
        }

        transaction.Commit();
    }

    private static void UpsertBagRow(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string instanceId,
        string key,
        string value)
    {
        connection.Execute(
            """
            INSERT INTO GeometryBag (
                InstanceId, Label, Formula, InputUnits, Units, Locked, Input, AdvancedGroup, Result)
            VALUES (@InstanceId, @Label, @Formula, '', '', 0, 0, '', '')
            ON CONFLICT(InstanceId, Label) DO UPDATE SET Formula = excluded.Formula
            """,
            new
            {
                InstanceId = instanceId,
                Label = key,
                Formula = value ?? ""
            },
            transaction);
    }

    private static PropertyRecord MapBag(BagStored row)
    {
        return new PropertyRecord
        {
            Label = row.Label ?? "",
            Formula = row.Formula ?? "",
            InputUnits = row.InputUnits ?? "",
            Units = row.Units ?? "",
            Locked = row.Locked != 0,
            Input = ToBagInt(row.Input),
            AdvancedGroup = row.AdvancedGroup ?? "",
            OrderIndex = ToBagInt(row.OrderIndex)
        };
    }

    private static int ToBagInt(long value)
    {
        if (value > int.MaxValue)
            return int.MaxValue;

        if (value < int.MinValue)
            return int.MinValue;

        return (int)value;
    }

    private sealed class BagStored
    {
        public string? Label { get; set; }

        public string? Formula { get; set; }

        public string? InputUnits { get; set; }

        public string? Units { get; set; }

        public long Locked { get; set; }

        public long Input { get; set; }

        public string? AdvancedGroup { get; set; }

        public long OrderIndex { get; set; }
    }

    private sealed class BagResult
    {
        public string? Label { get; set; }

        public string? Result { get; set; }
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
