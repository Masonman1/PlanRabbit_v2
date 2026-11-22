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
        var attempted = 0;
        var opened = 0;
        Exception? blocked = null;
        foreach (var store in storePaths)
        {
            if (string.IsNullOrWhiteSpace(store) || !Directory.Exists(store))
                continue;

            foreach (var folder in Directory.EnumerateDirectories(store))
            {
                var copy = ReplaceFolderBags(folder, linearToolIds, rows);
                attempted += copy.Attempted;
                opened += copy.Opened;
                blocked ??= copy.Blocked;
            }
        }

        if (attempted > 0 && opened == 0 && blocked is not null)
            throw blocked;
    }

    private static BagCopy ReplaceFolderBags(
        string folder,
        IReadOnlyList<string> linearToolIds,
        IReadOnlyList<(string Key, string Value)> rows)
    {
        var name = Path.GetFileName(folder);
        if (string.Equals(name, "_deleted", StringComparison.OrdinalIgnoreCase))
        {
            var copy = new BagCopy(0, 0, null);
            foreach (var child in Directory.EnumerateDirectories(folder))
                copy = copy.Add(ReplaceDatabaseBags(child, linearToolIds, rows));

            return copy;
        }

        return ReplaceDatabaseBags(folder, linearToolIds, rows);
    }

    private static BagCopy ReplaceDatabaseBags(
        string folder,
        IReadOnlyList<string> linearToolIds,
        IReadOnlyList<(string Key, string Value)> rows)
    {
        var database = Path.Combine(folder, "project.sqlite");
        if (!File.Exists(database))
            return new BagCopy(0, 0, null);

        try
        {
            using var connection = JobSqlite.Open(folder, SqliteOpenMode.ReadWrite);
            ReplaceBagRows(connection, linearToolIds, rows);
            return new BagCopy(1, 1, null);
        }
        catch (Exception error) when (CannotOpen(error))
        {
            return new BagCopy(1, 0, error);
        }
    }

    private static void ReplaceBagRows(
        SqliteConnection connection,
        IReadOnlyList<string> linearToolIds,
        IReadOnlyList<(string Key, string Value)> rows)
    {
        using var transaction = connection.BeginTransaction();
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS GeometryBag (
                InstanceId TEXT NOT NULL,
                PropertyKey TEXT NOT NULL,
                Value TEXT NOT NULL,
                PRIMARY KEY (InstanceId, PropertyKey),
                FOREIGN KEY (InstanceId) REFERENCES GeometryInstance(Id) ON DELETE CASCADE
            )
            """,
            transaction: transaction);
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

    private static bool CannotOpen(Exception error)
    {
        if (error is IOException or UnauthorizedAccessException)
            return true;

        if (error is not SqliteException sqlite)
            return false;

        const int perm = 3;
        const int busy = 5;
        const int locked = 6;
        const int readOnly = 8;
        const int io = 10;
        const int corrupt = 11;
        const int cantOpen = 14;
        const int notADatabase = 26;
        return sqlite.SqliteErrorCode is perm or busy or locked or readOnly or io or corrupt or cantOpen or notADatabase;
    }

    private readonly record struct BagCopy(int Attempted, int Opened, Exception? Blocked)
    {
        public BagCopy Add(BagCopy other)
        {
            return new BagCopy(Attempted + other.Attempted, Opened + other.Opened, Blocked ?? other.Blocked);
        }
    }
}
