using System.Globalization;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

internal static class PropertyStoreCompute
{
    internal static string Compute(
        PropertyValue row,
        IReadOnlyList<PropertyValue> draft,
        GeometryPrimitive.Target target,
        string? jobFolder)
    {
        if (row is null)
            throw new ArgumentNullException(nameof(row));

        if (string.Equals(row.Name, AppCatalog.ScaffoldTakeoff, StringComparison.Ordinal))
            return Takeoff(row, target, jobFolder);

        var results = FormulaMath.Results(Rows(draft), target, jobFolder);
        var name = row.Name ?? "";
        return results.TryGetValue(name, out var text) ? text : "";
    }

    private static string Takeoff(PropertyValue row, GeometryPrimitive.Target target, string? jobFolder)
    {
        var amount = GeometryPrimitive.Value(target, GeometryPrimitive.LinearTotal);
        var formula = amount.ToString(CultureInfo.InvariantCulture);
        var results = FormulaMath.Results(
            Rows(new[]
            {
                new PropertyValue
                {
                    Name = row.Name,
                    Formula = formula,
                    InputUnits = row.InputUnits,
                    Units = row.Units,
                    Type = row.Type,
                    DecimalPlaces = row.DecimalPlaces
                }
            }),
            target,
            jobFolder);
        var name = row.Name ?? "";
        return results.TryGetValue(name, out var text) ? text : "";
    }

    private static List<(string? Name, string? Formula, string? InputUnits, string? OutputUnits, string? Type, int DecimalPlaces)> Rows(
        IReadOnlyList<PropertyValue>? draft)
    {
        var items = new List<(string? Name, string? Formula, string? InputUnits, string? OutputUnits, string? Type, int DecimalPlaces)>();
        if (draft is null)
            return items;

        foreach (var item in draft)
        {
            if (item is null)
                continue;

            items.Add((item.Name, item.Formula, item.InputUnits, item.Units, item.Type, item.DecimalPlaces));
        }

        return items;
    }
}
