using System.Windows;
using System.Windows.Controls;

namespace Workbench.Editor;

internal static class BoolField
{
    internal static bool Matches(string? type)
    {
        return string.Equals(type, "bool", StringComparison.OrdinalIgnoreCase)
            || string.Equals(type, "checkbox", StringComparison.OrdinalIgnoreCase);
    }

    internal static Control Create(string? value)
    {
        return new CheckBox
        {
            VerticalAlignment = VerticalAlignment.Center,
            IsChecked = string.Equals(value, "1", StringComparison.Ordinal)
        };
    }

    internal static bool Owns(Control control)
    {
        return control is CheckBox;
    }

    internal static string Read(Control control)
    {
        return control is CheckBox box && box.IsChecked == true ? "1" : "0";
    }
}
