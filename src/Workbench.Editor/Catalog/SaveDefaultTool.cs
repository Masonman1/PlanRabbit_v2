using Dapper;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public static class SaveDefaultTool
{
    public static void Save(ToolTemplate tool, string? catalogPath = null)
    {
        if (tool is null || string.IsNullOrWhiteSpace(tool.Id) || !IsDefault(tool))
            return;

        var path = string.IsNullOrWhiteSpace(catalogPath) ? AppCatalog.DefaultPath() : catalogPath;
        new AppCatalog(path).LoadBag(tool.Id);
        PushMissing(path, tool.Id);
    }

    public static void SaveFormula(Definition definition, string? catalogPath = null)
    {
        if (definition is null)
            throw new ArgumentNullException(nameof(definition));

        var path = string.IsNullOrWhiteSpace(catalogPath) ? AppCatalog.DefaultPath() : catalogPath;
        new AppCatalog(path).SaveDefinition(definition);
    }

    private static void PushMissing(string path, string toolId)
    {
        using var connection = new AppCatalog(path).Open();
        var stored = connection.QuerySingleOrDefault<ToolTemplate>(
            """
            SELECT Id, Kind, Name, SourceId, IsDefault
            FROM ToolTemplate
            WHERE Id = @Id
            """,
            new { Id = toolId });
        if (stored is null || !IsDefault(stored))
            return;

        connection.Execute(
            """
            INSERT INTO ToolBag (ToolId, PropertyKey, Value)
            SELECT custom.Id, src.PropertyKey, src.Value
            FROM ToolTemplate AS custom
            INNER JOIN ToolBag AS src ON src.ToolId = @DefaultId
            WHERE custom.IsDefault = 0
              AND custom.Id <> @DefaultId
              AND custom.Id <> @LinearId
              AND lower(custom.Kind) = lower(@Kind)
              AND NOT EXISTS (
                  SELECT 1
                  FROM ToolBag AS have
                  WHERE have.ToolId = custom.Id
                    AND have.PropertyKey = src.PropertyKey)
            """,
            new
            {
                DefaultId = stored.Id,
                LinearId = ToolTemplate.LinearDefaultId,
                Kind = stored.Kind
            });
    }

    private static bool IsDefault(ToolTemplate tool)
    {
        return tool.IsDefault != 0
            || string.Equals(tool.Id, ToolTemplate.LinearDefaultId, StringComparison.Ordinal);
    }
}
