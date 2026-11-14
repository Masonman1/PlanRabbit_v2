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
}
