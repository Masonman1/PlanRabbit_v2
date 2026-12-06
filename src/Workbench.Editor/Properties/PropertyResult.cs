using System.Data.Common;
using System.IO;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

internal static class PropertyResult
{
    internal static IReadOnlyDictionary<string, string> DefinitionTypes(string? toolId)
    {
        var types = new Dictionary<string, string>(StringComparer.Ordinal);
        if (string.IsNullOrEmpty(toolId))
            return types;

        foreach (var row in new AppCatalog().ReadToolProperties(toolId))
        {
            if (row is null)
                continue;

            var label = (row.Name ?? "").Trim();
            if (label.Length == 0 || types.ContainsKey(label))
                continue;

            types[label] = row.Type ?? "";
        }

        return types;
    }

    internal static string ItemName(string? toolId)
    {
        if (string.IsNullOrEmpty(toolId))
            return "";

        try
        {
            return NameOf(new AppCatalog().ReadToolProperties(toolId), null, GeometryPrimitive.Target.Item, "");
        }
        catch (Exception error) when (Fault(error))
        {
            return "";
        }
    }

    internal static string InstanceName(string? folder, GeometryInstance? instance)
    {
        if (instance is null || string.IsNullOrEmpty(instance.Id) || string.IsNullOrEmpty(folder))
            return "";

        try
        {
            var path = Path.Combine(folder, "project.sqlite");
            var rows = new GeometryStore(path).ReadInstanceProperties(instance.Id);
            return NameOf(rows, DefinitionTypes(instance.ToolId), GeometryPrimitive.Target.Instance(instance), folder);
        }
        catch (Exception error) when (Fault(error))
        {
            return "";
        }
    }

    private static string NameOf(
        IReadOnlyList<PropertyRecord> rows,
        IReadOnlyDictionary<string, string>? types,
        GeometryPrimitive.Target target,
        string? jobFolder)
    {
        var items = new List<(string? Name, string? Formula, string? InputUnits, string? OutputUnits, string? Type, int DecimalPlaces)>();
        foreach (var row in rows)
        {
            if (row is null)
                continue;

            var label = row.Name ?? "";
            var type = row.Type ?? "";
            if (type.Length == 0
                && types is not null
                && types.TryGetValue(label.Trim(), out var defined))
                type = defined ?? "";

            items.Add((label, row.Formula, row.InputUnits, row.Units, type, row.DecimalPlaces));
        }

        var results = FormulaMath.Results(items, target, jobFolder);
        return results.TryGetValue(AppCatalog.ScaffoldName, out var text) ? text : "";
    }

    private static bool Fault(Exception error)
    {
        return error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException;
    }
}
