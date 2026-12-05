using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

internal static class UnitConvert
{
    internal static bool ScaleUsable(GeometryPrimitive.Target target, string? jobFolder)
    {
        if (string.IsNullOrEmpty(jobFolder) || target.Geometry is not GeometryInstance instance)
            return false;

        if (instance.Sections.Count == 0)
            return false;

        var pages = new HashSet<string>(StringComparer.Ordinal);
        foreach (var section in instance.Sections)
        {
            if (string.IsNullOrEmpty(section.PageId))
                return false;

            pages.Add(section.PageId);
        }

        var store = new PageStore();
        foreach (var pageId in pages)
        {
            if (!store.TryScaleFor(jobFolder, pageId, out _, out _))
                return false;
        }

        return true;
    }

    internal static double Apply(double value, string? inputUnits, string? outputUnits, bool scaleUsable)
    {
        var input = inputUnits ?? "";
        var output = outputUnits ?? "";
        if (string.Equals(input, output, StringComparison.Ordinal))
            return value;

        if (input.Length == 0 || output.Length == 0)
            return value;

        if (!Listed(input) || !Listed(output))
            return value;

        if (input == "$" || output == "$")
            return value;

        if (input == "Scale Units" || output == "Scale Units")
        {
            if (!scaleUsable)
                return value;

            if (input == "Scale Units")
                input = "FT";

            if (output == "Scale Units")
                output = "FT";

            if (string.Equals(input, output, StringComparison.Ordinal))
                return value;
        }

        if (!TryInches(input, out var inputInches) || !TryInches(output, out var outputInches))
            return value;

        return value * inputInches / outputInches;
    }

    private static bool TryInches(string unit, out double inches)
    {
        inches = 0;
        if (!Listed(unit))
            return false;

        switch (unit)
        {
            case "IN":
                inches = 1;
                return true;
            case "FT":
                inches = 12;
                return true;
            case "YD":
                inches = 36;
                return true;
            case "MI":
                inches = 63360;
                return true;
            case "MM":
                inches = 1d / 25.4;
                return true;
            case "CM":
                inches = 10d / 25.4;
                return true;
            case "M":
                inches = 1000d / 25.4;
                return true;
            case "KM":
                inches = 1000000d / 25.4;
                return true;
            default:
                return false;
        }
    }

    private static bool Listed(string unit)
    {
        foreach (var listed in PropertyColumns.Units)
        {
            if (string.Equals(listed, unit, StringComparison.Ordinal))
                return true;
        }

        return false;
    }
}
