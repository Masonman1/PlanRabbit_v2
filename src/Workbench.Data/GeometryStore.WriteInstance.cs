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
        }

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

        transaction.Commit();
    }

    internal static void ReplaceLinearBags(
        IReadOnlyList<string> storePaths,
        IReadOnlyList<string> linearToolIds,
        IReadOnlyList<(string Key, string Value)> rows)
    {
        foreach (var store in storePaths)
        {
            if (string.IsNullOrWhiteSpace(store) || !Directory.Exists(store))
                continue;

            foreach (var folder in Directory.EnumerateDirectories(store))
                ReplaceFolderBags(folder, linearToolIds, rows);
        }
    }

    private static void ReplaceFolderBags(
        string folder,
        IReadOnlyList<string> linearToolIds,
        IReadOnlyList<(string Key, string Value)> rows)
    {
        var name = Path.GetFileName(folder);
        if (string.Equals(name, "_deleted", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var child in Directory.EnumerateDirectories(folder))
                ReplaceDatabaseBags(child, linearToolIds, rows);

            return;
        }

        ReplaceDatabaseBags(folder, linearToolIds, rows);
    }

    private static void ReplaceDatabaseBags(
        string folder,
        IReadOnlyList<string> linearToolIds,
        IReadOnlyList<(string Key, string Value)> rows)
    {
        var database = Path.Combine(folder, "project.sqlite");
        if (!File.Exists(database))
            return;

        new GeometryStore(database).ReplaceBagRows(linearToolIds, rows);
    }

    private void ReplaceBagRows(
        IReadOnlyList<string> linearToolIds,
        IReadOnlyList<(string Key, string Value)> rows)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        connection.Execute("DELETE FROM GeometryBag", transaction: transaction);
        var instances = connection.Query<InstanceRow>(
            "SELECT Id, ToolId FROM GeometryInstance",
            transaction: transaction);
        foreach (var instance in instances)
        {
            if (!LinearTool(instance.ToolId, linearToolIds))
                continue;

            foreach (var row in rows)
            {
                connection.Execute(
                    """
                    INSERT INTO GeometryBag (InstanceId, PropertyKey, Value)
                    VALUES (@InstanceId, @PropertyKey, @Value)
                    """,
                    new
                    {
                        InstanceId = instance.Id,
                        PropertyKey = row.Key,
                        Value = row.Value
                    },
                    transaction);
            }
        }

        transaction.Commit();
    }

    private static bool LinearTool(string toolId, IReadOnlyList<string> linearToolIds)
    {
        if (string.IsNullOrEmpty(toolId))
            return false;

        foreach (var id in linearToolIds)
        {
            if (string.Equals(toolId, id, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}
