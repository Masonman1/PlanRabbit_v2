using Dapper;

namespace Workbench.Data;

public partial class AppCatalog
{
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
