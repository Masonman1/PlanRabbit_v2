using Dapper;
using Microsoft.Data.Sqlite;
using Workbench.Domain;

namespace Workbench.Data;

public partial class GeometryStore
{
    public IReadOnlyList<GeometryInstance> LoadJob()
    {
        using var connection = Open();
        if (!JobSqlite.TableExists(connection, "GeometryInstance"))
            return new List<GeometryInstance>();

        RequireInstanceRead(connection);
        var rows = connection.Query<InstanceRow>(
            "SELECT Id, ToolId, Type FROM GeometryInstance ORDER BY Id");
        var instances = new List<GeometryInstance>();
        foreach (var row in rows)
            instances.Add(ReadInstance(connection, row));

        return instances;
    }

    public GeometryInstance? LoadInstance(string instanceId)
    {
        if (string.IsNullOrEmpty(instanceId))
            return null;

        using var connection = Open();
        if (!JobSqlite.TableExists(connection, "GeometryInstance"))
            return null;

        RequireInstanceRead(connection);
        var row = connection.QuerySingleOrDefault<InstanceRow>(
            """
            SELECT Id, ToolId, Type
            FROM GeometryInstance
            WHERE Id = @Id
            """,
            new { Id = instanceId });
        return row is null ? null : ReadInstance(connection, row);
    }

    private static void RequireInstanceRead(SqliteConnection connection)
    {
        if (JobSqlite.TableExists(connection, "GeometrySection"))
            JobSqlite.RequireForeignKeys(connection, null, "GeometrySection", "Page.Id");

        if (JobSqlite.TableExists(connection, "GeometryInstancePage"))
        {
            JobSqlite.RequireForeignKeys(
                connection,
                null,
                "GeometryInstancePage",
                "GeometryInstance.Id",
                "Page.Id");
        }
    }

    private static GeometryInstance ReadInstance(SqliteConnection connection, InstanceRow row)
    {
        var instance = new GeometryInstance
        {
            Id = row.Id,
            ToolId = row.ToolId,
            Type = row.Type
        };
        if (!JobSqlite.TableExists(connection, "GeometrySection"))
            return instance;

        var sectionIds = connection.Query<long>(
            "SELECT Id FROM GeometrySection WHERE InstanceId = @Id ORDER BY Id",
            new { row.Id });
        foreach (var sectionId in sectionIds)
            instance.Sections.Add(ReadSection(connection, sectionId));

        return instance;
    }

    private sealed class InstanceRow
    {
        public string Id { get; set; } = "";

        public string ToolId { get; set; } = "";

        public string Type { get; set; } = "";
    }
}
