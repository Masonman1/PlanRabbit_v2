using Dapper;
using Microsoft.Data.Sqlite;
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
            var catalog = new AppCatalog();
            var custom = catalog.CustomToolBag(instance.ToolId);
            var rows = custom
                ? catalog.ReadToolProperties(instance.ToolId)
                : catalog.ReadTypeProperties(instance.Type);
            if (instance.Bag is not null)
                instance.Bag.Values.Clear();

            var writing = new List<BagWrite>();
            foreach (var row in rows)
            {
                if (row is null)
                    continue;

                var label = row.Label ?? "";
                if (SystemPrimitive(label))
                    continue;

                writing.Add(new BagWrite { Label = label, Value = row.Formula ?? "" });
            }

            foreach (var row in writing)
            {
                if (instance.Bag is not null)
                    instance.Bag.Values[row.Label] = row.Value;

                connection.Execute(
                    """
                    INSERT INTO GeometryBag (InstanceId, PropertyKey, Value)
                    VALUES (@InstanceId, @PropertyKey, @Value)
                    """,
                    new
                    {
                        InstanceId = instance.Id,
                        PropertyKey = row.Label,
                        Value = row.Value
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
                    if (SystemPrimitive(entry.Key))
                        continue;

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

    public IReadOnlyDictionary<string, string> ReadInstanceBag(string instanceId)
    {
        var pairs = new Dictionary<string, string>(StringComparer.Ordinal);
        if (string.IsNullOrEmpty(instanceId))
            return pairs;

        using var connection = Open();
        var rows = connection.Query<BagFormula>(
            """
            SELECT PropertyKey, Value
            FROM GeometryBag
            WHERE InstanceId = @InstanceId
            ORDER BY PropertyKey
            """,
            new { InstanceId = instanceId });
        foreach (var row in rows)
        {
            if (string.IsNullOrEmpty(row.PropertyKey))
                continue;

            pairs[row.PropertyKey] = row.Value ?? "";
        }

        return pairs;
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

            connection.Execute(
                """
                INSERT INTO GeometryBag (InstanceId, PropertyKey, Value)
                VALUES (@InstanceId, @PropertyKey, @Value)
                ON CONFLICT(InstanceId, PropertyKey) DO UPDATE SET Value = excluded.Value
                """,
                new
                {
                    InstanceId = instanceId,
                    PropertyKey = entry.Key,
                    Value = entry.Value ?? ""
                },
                transaction);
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

    public void RenameInstanceLabel(string instanceId, string previous, string label)
    {
        if (string.IsNullOrEmpty(instanceId) || string.IsNullOrEmpty(previous) || string.IsNullOrEmpty(label))
            return;

        if (string.Equals(previous, label, StringComparison.Ordinal))
            return;

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var taken = connection.ExecuteScalar<long>(
            """
            SELECT COUNT(*)
            FROM GeometryBag
            WHERE InstanceId = @InstanceId AND PropertyKey = @Label
            """,
            new { InstanceId = instanceId, Label = label },
            transaction);
        if (taken != 0)
        {
            transaction.Commit();
            return;
        }

        var updated = connection.Execute(
            """
            UPDATE GeometryBag
            SET PropertyKey = @Label
            WHERE InstanceId = @InstanceId AND PropertyKey = @Previous
            """,
            new { InstanceId = instanceId, Label = label, Previous = previous },
            transaction);
        if (updated == 1)
            RewriteBagValues(connection, transaction, instanceId, previous, label);

        transaction.Commit();
    }

    internal void RewriteBagFormulas(string previous, string next)
    {
        if (string.IsNullOrEmpty(previous) || string.IsNullOrEmpty(next))
            return;

        if (string.Equals(previous, next, StringComparison.Ordinal))
            return;

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        RewriteBagValues(connection, transaction, null, previous, next);
        transaction.Commit();
    }

    private static void RewriteBagValues(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string? instanceId,
        string previous,
        string next)
    {
        var rows = instanceId is null
            ? connection.Query<BagFormula>(
                "SELECT InstanceId, PropertyKey, Value FROM GeometryBag",
                transaction: transaction).ToList()
            : connection.Query<BagFormula>(
                """
                SELECT InstanceId, PropertyKey, Value
                FROM GeometryBag
                WHERE InstanceId = @InstanceId
                """,
                new { InstanceId = instanceId },
                transaction).ToList();
        foreach (var row in rows)
        {
            if (string.IsNullOrEmpty(row.InstanceId) || string.IsNullOrEmpty(row.PropertyKey))
                continue;

            var rewritten = AppCatalog.ReplacePropertyLabel(row.Value ?? "", previous, next);
            if (string.Equals(rewritten, row.Value ?? "", StringComparison.Ordinal))
                continue;

            connection.Execute(
                """
                UPDATE GeometryBag
                SET Value = @Value
                WHERE InstanceId = @InstanceId AND PropertyKey = @PropertyKey
                """,
                new { row.InstanceId, row.PropertyKey, Value = rewritten },
                transaction);
        }
    }

    private sealed class BagFormula
    {
        public string? InstanceId { get; set; }

        public string? PropertyKey { get; set; }

        public string? Value { get; set; }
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

    internal void InsertBagForTypes(IReadOnlyList<string> types, string label, string formula)
    {
        if (types is null || types.Count == 0 || label is null)
            return;

        var accepted = new HashSet<string>(types, StringComparer.Ordinal);
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var instances = connection.Query<InstanceType>(
            "SELECT Id, Type FROM GeometryInstance",
            transaction: transaction);
        foreach (var instance in instances)
        {
            if (string.IsNullOrEmpty(instance.Id))
                continue;

            if (!accepted.Contains(AppCatalog.CanonicalType(instance.Type)))
                continue;

            connection.Execute(
                """
                INSERT INTO GeometryBag (InstanceId, PropertyKey, Value)
                VALUES (@InstanceId, @PropertyKey, @Value)
                ON CONFLICT(InstanceId, PropertyKey) DO NOTHING
                """,
                new
                {
                    InstanceId = instance.Id,
                    PropertyKey = label,
                    Value = formula ?? ""
                },
                transaction);
        }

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

    private sealed class BagWrite
    {
        public string Label { get; set; } = "";

        public string Value { get; set; } = "";
    }

    private sealed class InstanceType
    {
        public string? Id { get; set; }

        public string? Type { get; set; }
    }
}
