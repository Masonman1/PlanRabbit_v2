using Dapper;

namespace Workbench.Data;

public partial class AppCatalog
{
    public string ReadItemKind(string toolId)
    {
        if (string.IsNullOrEmpty(toolId))
            return "";

        using var connection = Open();
        return connection.ExecuteScalar<string>(
            """
            SELECT Kind
            FROM ToolTemplate
            WHERE Id = @Id
            """,
            new { Id = toolId }) ?? "";
    }
}
