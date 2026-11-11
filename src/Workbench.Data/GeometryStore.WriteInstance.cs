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
        AddVisibleColumn(connection, transaction);

        var instanceCount = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM GeometryInstance WHERE Id = @Id",
            new { instance.Id },
            transaction);
        var visible = instance.Visible ? 1 : 0;
        if (instanceCount == 0)
        {
            connection.Execute(
                """
                INSERT INTO GeometryInstance (Id, ToolId, Name, Color, Type, Visible)
                VALUES (@Id, @ToolId, @Name, @Color, @Type, @Visible)
                """,
                new
                {
                    instance.Id,
                    instance.ToolId,
                    instance.Name,
                    instance.Color,
                    instance.Type,
                    Visible = visible
                },
                transaction);
        }
        else
        {
            var updated = connection.Execute(
                """
                UPDATE GeometryInstance
                SET Color = @Color, Visible = @Visible
                WHERE Id = @Id
                """,
                new
                {
                    instance.Id,
                    instance.Color,
                    Visible = visible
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

    public void ReadVisible(IReadOnlyList<GeometryInstance> instances)
    {
        if (instances is null || instances.Count == 0)
            return;

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        AddVisibleColumn(connection, transaction);
        var rows = connection.Query<VisibleRow>(
            "SELECT Id, Visible FROM GeometryInstance",
            transaction: transaction);
        var visible = new Dictionary<string, bool>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            if (row.Id.Length == 0)
                continue;

            visible[row.Id] = row.Visible != 0;
        }

        foreach (var instance in instances)
        {
            if (instance is null || instance.Id.Length == 0)
                continue;

            if (visible.TryGetValue(instance.Id, out var shown))
                instance.Visible = shown;
        }

        transaction.Commit();
    }

    private static void AddVisibleColumn(SqliteConnection connection, SqliteTransaction? transaction)
    {
        var present = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM pragma_table_info('GeometryInstance') WHERE name = 'Visible'",
            transaction: transaction);
        if (present != 0)
            return;

        connection.Execute(
            "ALTER TABLE GeometryInstance ADD COLUMN Visible INTEGER NOT NULL DEFAULT 1",
            transaction: transaction);
    }

    private sealed class VisibleRow
    {
        public string Id { get; set; } = "";

        public long Visible { get; set; }
    }
}
