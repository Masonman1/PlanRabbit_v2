using System.Windows.Controls;
using Workbench.Data;

namespace Workbench.Editor;

internal static class NumberField
{
    internal static bool Matches(string? type)
    {
        return string.Equals(type, "number", StringComparison.OrdinalIgnoreCase);
    }

    internal static Control Create(string? key, string? value)
    {
        var box = LineField.Create(value);
        if (string.Equals(key, AppCatalog.ScaffoldTakeoff, StringComparison.Ordinal))
            box.IsReadOnly = true;

        return box;
    }
}
