using Dapper;
using Workbench.Domain;

namespace Workbench.Data;

public partial class GeometryStore
{
    public IReadOnlyList<GeometryInstance> LoadJob()
    {
        using var connection = Open();
        if (!JobSqlite.TableExists(connection, "GeometryInstance"))
            return new List<GeometryInstance>();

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

        var rows = connection.Query<InstanceRow>(
            "SELECT Id, ToolId, Type FROM GeometryInstance ORDER BY Id");

        var sections = JobSqlite.TableExists(connection, "GeometrySection");
        var instances = new List<GeometryInstance>();
        foreach (var row in rows)
        {
            var instance = new GeometryInstance
            {
                Id = row.Id,
                ToolId = row.ToolId,
                Type = row.Type
            };

            if (sections)
            {
                var sectionIds = connection.Query<long>(
                    "SELECT Id FROM GeometrySection WHERE InstanceId = @Id ORDER BY Id",
                    new { row.Id });
                foreach (var sectionId in sectionIds)
                    instance.Sections.Add(ReadSection(connection, sectionId));
            }

            instances.Add(instance);
        }

        return instances;
    }

    private sealed class InstanceRow
    {
        public string Id { get; set; } = "";

        public string ToolId { get; set; } = "";

        public string Type { get; set; } = "";
    }
}
