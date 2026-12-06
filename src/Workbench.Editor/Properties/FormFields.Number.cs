using System.Globalization;
using System.Windows.Controls;
using Workbench.Data;

namespace Workbench.Editor;

internal static class NumberField
{
    internal static bool Matches(string? type)
    {
        return string.Equals(type, AppCatalog.TypeNumber, StringComparison.Ordinal);
    }

    internal static string Present(string? value, string? formula, int decimalPlaces)
    {
        if (string.IsNullOrEmpty(value))
            return "";

        if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            || !double.IsFinite(number))
            return value;

        return FormulaMath.Format(number, FormulaMath.DisplayPlaces(formula, decimalPlaces));
    }

    internal static Control Create(string? key, string? value)
    {
        var box = LineField.Create(value);
        if (string.Equals(key, AppCatalog.ScaffoldTakeoff, StringComparison.Ordinal))
            box.IsReadOnly = true;

        return box;
    }
}
