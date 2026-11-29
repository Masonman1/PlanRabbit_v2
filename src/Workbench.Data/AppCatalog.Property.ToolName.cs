using Dapper;

namespace Workbench.Data;

public partial class AppCatalog
{
    public string ReadToolName(string toolId)
    {
        if (string.IsNullOrEmpty(toolId))
            return "";

        using var connection = Open();
        return connection.ExecuteScalar<string>(
            """
            SELECT Name
            FROM ToolTemplate
            WHERE Id = @Id
            """,
            new { Id = toolId }) ?? "";
    }

    public int WriteToolName(string toolId, string name)
    {
        if (string.IsNullOrEmpty(toolId))
            return 0;

        var trimmed = (name ?? "").Trim();
        if (trimmed.Length == 0)
            return 0;

        using var connection = Open();
        return connection.Execute(
            """
            UPDATE ToolTemplate
            SET Name = @Name
            WHERE Id = @Id
            """,
            new { Name = trimmed, Id = toolId });
    }
}
