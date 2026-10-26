using Dapper;
using Workbench.Domain;

namespace Workbench.Data;

public partial class GeometryStore
{
    public IReadOnlyList<GeometryInstance> LoadJob()
    {
        using var connection = Open();
        var rows = connection.Query<InstanceRow>(
            "SELECT Id, ToolId, Name, Color, Type FROM GeometryInstance ORDER BY Id");

        var instances = new List<GeometryInstance>();
        foreach (var row in rows)
        {
            var instance = new GeometryInstance
            {
                Id = row.Id,
                ToolId = row.ToolId,
                Name = row.Name,
                Color = row.Color,
                Type = row.Type
            };

            var bag = connection.Query<BagRow>(
                "SELECT PropertyKey, Value FROM GeometryBag WHERE InstanceId = @Id ORDER BY PropertyKey",
                new { row.Id });
            foreach (var entry in bag)
                instance.Bag.Values[entry.PropertyKey] = entry.Value;

            var sectionIds = connection.Query<long>(
                "SELECT Id FROM GeometrySection WHERE InstanceId = @Id ORDER BY Id",
                new { row.Id });
            foreach (var sectionId in sectionIds)
                instance.Sections.Add(ReadSection(connection, sectionId));

            instances.Add(instance);
        }

        return instances;
    }

    private sealed class InstanceRow
    {
        public string Id { get; set; } = "";

        public string ToolId { get; set; } = "";

        public string Name { get; set; } = "";

        public string Color { get; set; } = "";

        public string Type { get; set; } = "";
    }

    private sealed class BagRow
    {
        public string PropertyKey { get; set; } = "";

        public string Value { get; set; } = "";
    }
}
