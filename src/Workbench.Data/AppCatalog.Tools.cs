using Dapper;
using Workbench.Domain;

namespace Workbench.Data;

public partial class AppCatalog
{
    public ToolTemplate? CopyDefault(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return null;

        using var connection = Open();
        var copy = new ToolTemplate
        {
            Id = Guid.NewGuid().ToString("N"),
            Kind = ToolTemplate.LinearKind,
            Name = name,
            SourceId = ToolTemplate.LinearDefaultId,
            IsDefault = 0
        };

        using var transaction = connection.BeginTransaction();
        connection.Execute(
            """
            INSERT INTO ToolTemplate (Id, Kind, Name, SourceId, IsDefault)
            VALUES (@Id, @Kind, @Name, @SourceId, @IsDefault)
            """,
            copy,
            transaction);
        connection.Execute(
            """
            INSERT INTO ToolBag (ToolId, PropertyKey, Value)
            SELECT @Id, PropertyKey, Value
            FROM ToolBag
            WHERE ToolId = @SourceId
            """,
            new { copy.Id, SourceId = ToolTemplate.LinearDefaultId },
            transaction);
        transaction.Commit();
        return copy;
    }

    public IReadOnlyDictionary<string, string> LoadBag(string toolId)
    {
        using var connection = Open();
        var rows = connection.Query<ToolBagRow>(
            """
            SELECT PropertyKey, Value
            FROM ToolBag
            WHERE ToolId = @ToolId
            ORDER BY PropertyKey
            """,
            new { ToolId = toolId });
        var values = new Dictionary<string, string>();
        foreach (var row in rows)
            values[row.PropertyKey] = row.Value;

        return values;
    }

    private sealed class ToolBagRow
    {
        public string PropertyKey { get; set; } = "";

        public string Value { get; set; } = "";
    }
}
