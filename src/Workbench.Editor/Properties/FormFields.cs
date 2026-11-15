using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

internal static class FormFields
{
    internal static Control Create(PropertyKey key, string value)
    {
        var type = key.ValueType ?? "";
        if (string.Equals(type, "bool", StringComparison.OrdinalIgnoreCase))
            return Bool(value);

        if (string.Equals(type, "color", StringComparison.OrdinalIgnoreCase))
            return Color(value);

        if (string.Equals(type, "memo", StringComparison.OrdinalIgnoreCase))
            return Memo(value);

        if (string.Equals(type, "number", StringComparison.OrdinalIgnoreCase))
            return Number(key, value);

        return Line(value);
    }

    private static Control Bool(string value)
    {
        return new CheckBox
        {
            Margin = new Thickness(0, 4, 0, 4),
            VerticalAlignment = VerticalAlignment.Center,
            IsChecked = string.Equals(value, "1", StringComparison.Ordinal)
                || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase)
        };
    }

    private static TextBox Color(string value)
    {
        var box = Line(value);
        box.IsReadOnly = true;
        box.PreviewMouseLeftButtonDown += PickColor;
        return box;
    }

    private static TextBox Memo(string value)
    {
        return new TextBox
        {
            Margin = new Thickness(0, 4, 0, 4),
            Text = value ?? "",
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = 64,
            VerticalContentAlignment = VerticalAlignment.Top,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
    }

    private static TextBox Number(PropertyKey key, string value)
    {
        var box = Line(value);
        if (string.Equals(key.Key, AppCatalog.ScaffoldTakeoff, StringComparison.Ordinal))
            box.IsReadOnly = true;

        return box;
    }

    private static TextBox Line(string value)
    {
        return new TextBox
        {
            Margin = new Thickness(0, 4, 0, 4),
            Text = value ?? ""
        };
    }

    private static void PickColor(object sender, MouseButtonEventArgs e)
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
