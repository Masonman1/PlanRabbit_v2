using System.Data.Common;
using System.IO;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

internal static class PropertyResult
{
    internal static string ItemName(string? toolId)
    {
        if (string.IsNullOrEmpty(toolId))
            return "";

        try
        {
            return NameOf(new AppCatalog().ReadToolProperties(toolId), GeometryPrimitive.Target.Item, "");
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
            return NameOf(rows, GeometryPrimitive.Target.Instance(instance), folder);
        }
        catch (Exception error) when (Fault(error))
        {
            return "";
        }
    }

    private static string NameOf(
        IReadOnlyList<PropertyRecord> rows,
        GeometryPrimitive.Target target,
        string? jobFolder)
    {
        var items = new List<(string? Name, string? Formula, string? InputUnits, string? OutputUnits, string? Type, int DecimalPlaces)>();
        foreach (var row in rows)
        {
            if (row is null)
                continue;

            items.Add((row.Name ?? "", row.Formula, row.InputUnits, row.Units, row.Type ?? "", row.DecimalPlaces));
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
