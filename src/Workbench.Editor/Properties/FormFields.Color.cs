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

    private static void Pick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (sender is not TextBox box)
            return;

        var owner = Window.GetWindow(box);
        if (owner is null || !ColorDialog.TryPick(owner, box.Text, out var hex))
            return;

        box.Text = hex;
    }
}
