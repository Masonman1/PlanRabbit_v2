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

    internal static void ClearGeometryBags(IReadOnlyList<string> storePaths)
    {
        if (storePaths is null)
            return;

        foreach (var store in storePaths)
        {
            if (string.IsNullOrWhiteSpace(store) || !Directory.Exists(store))
                continue;

            foreach (var folder in Directory.EnumerateDirectories(store))
                ClearFolderBag(folder);
        }
    }

    private static void ClearFolderBag(string folder)
    {
        var name = Path.GetFileName(folder);
        if (string.Equals(name, "_deleted", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var child in Directory.EnumerateDirectories(folder))
                ClearDatabaseBag(child);

            return;
        }

        ClearDatabaseBag(folder);
    }

    private static void ClearDatabaseBag(string folder)
    {
        var database = Path.Combine(folder, "project.sqlite");
        if (!File.Exists(database))
            return;

        new GeometryStore(database).DeleteBagRows();
    }

    private void DeleteBagRows()
    {
        using var connection = Open();
        connection.Execute("DELETE FROM GeometryBag");
    }
}
