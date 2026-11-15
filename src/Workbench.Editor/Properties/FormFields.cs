using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

internal static class FormFields
{
    internal const double Step = 8;

    internal const double LabelWidth = 160;

    internal const double MemoHeight = 64;

    private static readonly Thickness Gap = new(0, 0, 0, Step);

    private static readonly Dictionary<string, double> Widths = new(StringComparer.Ordinal);

    private static readonly Dictionary<string, double> Heights = new(StringComparer.Ordinal);

    internal static Control Create(PropertyKey key, string value)
    {
        var type = key.ValueType ?? "";
        Control control;
        if (string.Equals(type, "bool", StringComparison.OrdinalIgnoreCase))
            control = Bool(value);
        else if (string.Equals(type, "color", StringComparison.OrdinalIgnoreCase))
            control = Color(value);
        else if (string.Equals(type, "memo", StringComparison.OrdinalIgnoreCase))
            control = Memo(value);
        else if (string.Equals(type, "number", StringComparison.OrdinalIgnoreCase))
            control = Number(key, value);
        else
            control = Line(value);

        ApplySize(control, key);
        return control;
    }

    internal static bool IsMemo(PropertyKey key)
    {
        return string.Equals(key.ValueType, "memo", StringComparison.OrdinalIgnoreCase);
    }

    internal static void SetWidth(string key, double width)
    {
        if (string.IsNullOrEmpty(key))
            return;

        Widths[key] = Snap(width);
    }

    internal static void SetHeight(string key, double height)
    {
        if (string.IsNullOrEmpty(key))
            return;

        Heights[key] = Snap(height);
    }

    internal static void ApplySize(Control control, PropertyKey key)
    {
        if (string.IsNullOrEmpty(key.Key))
            return;

        if (Widths.TryGetValue(key.Key, out var width))
        {
            control.Width = width;
            control.HorizontalAlignment = HorizontalAlignment.Left;
        }

        if (!IsMemo(key) || !Heights.TryGetValue(key.Key, out var height))
            return;

        control.MinHeight = 0;
        control.Height = height;
        control.VerticalAlignment = VerticalAlignment.Top;
    }

    internal static double Snap(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value) || value < Step)
            return Step;

        return Math.Round(value / Step, MidpointRounding.AwayFromZero) * Step;
    }

    internal static double SnapUp(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0)
            return Step;

        return Math.Ceiling((value / Step) - 1e-9) * Step;
    }

    internal static void Place(Grid grid, FrameworkElement caption, FrameworkElement editor)
    {
        if (grid.ColumnDefinitions.Count > 0)
            grid.ColumnDefinitions[0].Width = new GridLength(LabelWidth);

        caption.Margin = Gap;
        editor.Margin = Gap;
        var row = grid.RowDefinitions.Count;
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(SnapUp(Band(caption, editor))) });
        Adopt(grid, caption);
        Adopt(grid, editor);
        Grid.SetRow(caption, row);
        Grid.SetColumn(caption, 0);
        Grid.SetRow(editor, row);
        Grid.SetColumn(editor, 1);
        caption.Visibility = Visibility.Visible;
        editor.Visibility = Visibility.Visible;
    }

    private static double Band(FrameworkElement caption, FrameworkElement editor)
    {
        caption.Measure(new Size(LabelWidth, double.PositiveInfinity));
        var width = double.IsNaN(editor.Width) ? double.PositiveInfinity : editor.Width;
        editor.Measure(new Size(Math.Max(width, Step), double.PositiveInfinity));
        return Math.Max(caption.DesiredSize.Height, editor.DesiredSize.Height);
    }

    private static void Adopt(Grid grid, FrameworkElement element)
    {
        if (ReferenceEquals(element.Parent, grid))
            return;

        if (element.Parent is Panel panel)
            panel.Children.Remove(element);

        grid.Children.Add(element);
    }

    private static Control Bool(string value)
    {
        return new CheckBox
        {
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
            Text = value ?? "",
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = MemoHeight,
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
