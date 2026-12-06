using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Workbench.Data;

namespace Workbench.Editor;

internal static class ColorField
{
    internal static bool Matches(string? type)
    {
        return string.Equals(type, AppCatalog.TypeColor, StringComparison.Ordinal);
    }

    internal static Control Create(string? value)
    {
        var box = LineField.Create(value);
        box.IsReadOnly = true;
        box.PreviewMouseLeftButtonDown += Pick;
        return box;
    }

    internal static bool TryPick(Window? owner, string? current, out string hex)
    {
        hex = "";
        if (owner is null)
            return false;

        return ColorDialog.TryPick(owner, current, out hex);
    }

    private static void Pick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (sender is not TextBox box)
            return;

        if (!TryPick(Window.GetWindow(box), box.Text, out var hex))
            return;

        box.Text = hex;
    }
}
