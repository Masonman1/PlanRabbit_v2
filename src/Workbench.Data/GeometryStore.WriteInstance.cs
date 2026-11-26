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

        UpsertBagRow(connection, transaction, instance.Id, AppCatalog.ScaffoldName, name ?? "");
        UpsertBagRow(connection, transaction, instance.Id, AppCatalog.ScaffoldColor, color ?? "");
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

    public string ReadBagValue(string instanceId, string key)
    {
        if (string.IsNullOrEmpty(instanceId) || string.IsNullOrEmpty(key))
            return "";

        using var connection = Open();
        var value = connection.ExecuteScalar<string>(
            """
            SELECT Value
            FROM GeometryBag
            WHERE InstanceId = @InstanceId AND PropertyKey = @Key
            """,
            new { InstanceId = instanceId, Key = key });
        return value ?? "";
    }

    public int UpdateBagValue(string instanceId, string propertyKey, string value)
    {
        if (string.IsNullOrEmpty(instanceId) || string.IsNullOrEmpty(propertyKey))
            return 0;

        using var connection = Open();
        return connection.Execute(
            """
            UPDATE GeometryBag
            SET Value = @Value
            WHERE InstanceId = @InstanceId AND PropertyKey = @PropertyKey
            """,
            new
            {
                InstanceId = instanceId,
                PropertyKey = propertyKey,
                Value = value ?? ""
            });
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
            INSERT INTO GeometryBag (InstanceId, PropertyKey, Value)
            VALUES (@InstanceId, @PropertyKey, @Value)
            ON CONFLICT(InstanceId, PropertyKey) DO UPDATE SET Value = excluded.Value
            """,
            new
            {
                InstanceId = instanceId,
                PropertyKey = key,
                Value = value ?? ""
            },
            transaction);
    }

    private sealed class BagFormula
    {
        public string? PropertyKey { get; set; }

        public string? Value { get; set; }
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
}
