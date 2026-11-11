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
                SET Color = @Color
                WHERE Id = @Id
                """,
                new
                {
                    instance.Id,
                    instance.Color
                },
                transaction);
            if (updated != 1)
                throw new InvalidOperationException("Instance is not stored.");
        }

        var bagCount = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM GeometryBag WHERE InstanceId = @Id",
            new { instance.Id },
            transaction);
        if (bagCount == 0 && instance.Bag is not null)
        {
            foreach (var entry in instance.Bag.Values)
            {
                connection.Execute(
                    """
                    INSERT INTO GeometryBag (InstanceId, PropertyKey, Value)
                    VALUES (@InstanceId, @PropertyKey, @Value)
                    """,
                    new
                    {
                        InstanceId = instance.Id,
                        PropertyKey = entry.Key,
                        Value = entry.Value
                    },
                    transaction);
            }
        }

        transaction.Commit();
    }

    public void WritePageVisible(string instanceId, string pageId, bool visible)
    {
        if (string.IsNullOrEmpty(instanceId) || string.IsNullOrEmpty(pageId))
            throw new InvalidOperationException("Instance is not stored.");

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        EnsureInstancePage(connection, transaction);
        var stored = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM GeometryInstance WHERE Id = @instanceId",
            new { instanceId },
            transaction);
        if (stored != 1)
            throw new InvalidOperationException("Instance is not stored.");

        connection.Execute(
            """
            INSERT INTO GeometryInstancePage (InstanceId, PageId, Visible)
            VALUES (@instanceId, @pageId, @visible)
            ON CONFLICT(InstanceId, PageId) DO UPDATE SET Visible = excluded.Visible
            """,
            new
            {
                instanceId,
                pageId,
                visible = visible ? 1 : 0
            },
            transaction);
        transaction.Commit();
    }

    public IReadOnlyList<(string InstanceId, string PageId, bool Visible)> ReadPageVisible()
    {
        using var connection = Open();
        if (!JobSqlite.TableExists(connection, "GeometryInstancePage"))
            return Array.Empty<(string, string, bool)>();

        var rows = connection.Query<PageVisibleRow>(
            "SELECT InstanceId, PageId, Visible FROM GeometryInstancePage");
        var list = new List<(string InstanceId, string PageId, bool Visible)>();
        foreach (var row in rows)
        {
            if (string.IsNullOrEmpty(row.InstanceId) || string.IsNullOrEmpty(row.PageId))
                continue;

            list.Add((row.InstanceId, row.PageId, row.Visible != 0));
        }

        return list;
    }

    private static void EnsureInstancePage(SqliteConnection connection, SqliteTransaction transaction)
    {
        if (JobSqlite.TableExists(connection, transaction, "GeometryInstancePage"))
            return;

        connection.Execute(
            """
            CREATE TABLE GeometryInstancePage (
                InstanceId TEXT NOT NULL,
                PageId TEXT NOT NULL,
                Visible INTEGER NOT NULL,
                PRIMARY KEY (InstanceId, PageId)
            )
            """,
            transaction: transaction);
    }

    private sealed class PageVisibleRow
    {
        public string InstanceId { get; set; } = "";

        public string PageId { get; set; } = "";

        public long Visible { get; set; }
    }
}
