using Dapper;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public static class LinearToolList
{
    public static IReadOnlyList<ToolTemplate> Load()
    {
        return Order(Read());
    }

    public static IReadOnlyList<ToolTemplate> Order(IReadOnlyList<ToolTemplate> rows)
    {
        ToolTemplate? def = null;
        var custom = new List<ToolTemplate>();
        foreach (var tool in rows)
        {
            if (!IsLinear(tool))
                continue;

            if (IsDefault(tool))
                def = PreferDefault(def, tool);
            else
                custom.Add(tool);
        }

        if (custom.Count > 1)
        {
            var catalog = new AppCatalog();
            custom.Sort((left, right) => CompareName(catalog, left, right));
        }

        def ??= DefaultTool();
        custom.Insert(0, def);
        return custom;
    }

    public static bool IsDefault(ToolTemplate tool)
    {
        return tool.IsDefault != 0;
    }

    public static ToolTemplate? StoredDefault()
    {
        foreach (var tool in Read())
        {
            if (!string.Equals(tool.Id, ToolTemplate.LinearDefaultId, StringComparison.Ordinal))
                continue;

            if (!IsDefault(tool))
                continue;

            return tool;
        }

        return null;
    }

    // A missing catalog throws. Read no longer returns an empty list.
    private static List<ToolTemplate> Read()
    {
        using var connection = new AppCatalog().Open();
        return connection.Query<ToolTemplate>(
            """
            SELECT Id, Kind, IsDefault
            FROM ToolTemplate
            WHERE Kind = @Kind
            """,
            new { Kind = ToolTemplate.LinearKind }).ToList();
    }

    private static bool IsLinear(ToolTemplate tool)
    {
        return string.Equals(tool.Kind, ToolTemplate.LinearKind, StringComparison.OrdinalIgnoreCase);
    }

    private static ToolTemplate PreferDefault(ToolTemplate? current, ToolTemplate candidate)
    {
        if (current is null)
            return candidate;

        return current;
    }

    private static ToolTemplate DefaultTool()
    {
        return new ToolTemplate
        {
            Id = ToolTemplate.LinearDefaultId,
            Kind = ToolTemplate.LinearKind,
            IsDefault = 1
        };
    }

    private static int CompareName(AppCatalog catalog, ToolTemplate left, ToolTemplate right)
    {
        var name = string.Compare(
            catalog.ReadItemName(left.Id),
            catalog.ReadItemName(right.Id),
            StringComparison.OrdinalIgnoreCase);
        if (name != 0)
            return name;

        return string.Compare(left.Id, right.Id, StringComparison.Ordinal);
    }
}
