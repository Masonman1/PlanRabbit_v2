using System.Data.Common;
using System.IO;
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

    private const string SameRowKey = "form-same-row";

    private static readonly Dictionary<string, double> Widths = new(StringComparer.Ordinal);

    private static readonly Dictionary<string, double> Heights = new(StringComparer.Ordinal);

    private static readonly HashSet<string> SameRows = new(StringComparer.Ordinal);

    private static bool _sameReady;

    private static bool _sameDirty;

    private static string _sameSaved = "";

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

    internal static bool IsSameRow(string key)
    {
        if (string.IsNullOrEmpty(key))
            return false;

        EnsureSameRow();
        return SameRows.Contains(key);
    }

    internal static void SetSameRow(string key, bool same)
    {
        if (string.IsNullOrEmpty(key))
            return;

        EnsureSameRow();
        var changed = same ? SameRows.Add(key) : SameRows.Remove(key);
        if (!changed)
            return;

        _sameDirty = true;
        SaveSameRow();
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

    internal static FieldLayout Place(Grid grid, IReadOnlyList<FieldSlot> fields)
    {
        grid.RowDefinitions.Clear();
        if (fields.Count == 0)
        {
            SetPairColumns(grid, 1);
            return new FieldLayout(0, 0);
        }

        var flags = new bool[fields.Count];
        for (var index = 0; index < fields.Count; index++)
            flags[index] = fields[index].SameRow;

        var rows = Group(flags);
        var slots = 0;
        foreach (var row in rows)
            slots = Math.Max(slots, row.Count);

        SetPairColumns(grid, slots);
        var widest = 0d;
        var explicitWidth = 0d;
        foreach (var row in rows)
        {
            var band = 0d;
            var content = 0d;
            var rowExplicit = 0d;
            foreach (var index in row)
            {
                var field = fields[index];
                field.Caption.Margin = Gap;
                field.Editor.Margin = Gap;
                band = Math.Max(band, Band(field.Caption, field.Editor));
                var span = EditorSpan(field.Editor);
                rowExplicit += span;
                var editor = span;
                if (editor <= 0 && row.Count > 1)
                    editor = LabelWidth;

                content += LabelWidth + editor;
            }

            widest = Math.Max(widest, content);
            explicitWidth = Math.Max(explicitWidth, rowExplicit);
            var rowIndex = grid.RowDefinitions.Count;
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(SnapUp(band)) });
            for (var slot = 0; slot < row.Count; slot++)
            {
                var field = fields[row[slot]];
                Adopt(grid, field.Caption);
                Adopt(grid, field.Editor);
                Grid.SetRow(field.Caption, rowIndex);
                Grid.SetColumn(field.Caption, slot * 2);
                Grid.SetRow(field.Editor, rowIndex);
                Grid.SetColumn(field.Editor, slot * 2 + 1);
                Grid.SetColumnSpan(field.Caption, 1);
                Grid.SetColumnSpan(field.Editor, 1);
                field.Caption.Visibility = Visibility.Visible;
                field.Editor.Visibility = Visibility.Visible;
            }
        }

        if (slots == 1 && explicitWidth <= 0)
            return new FieldLayout(rows.Count, LabelWidth);

        return new FieldLayout(rows.Count, widest);
    }

    internal static int Hit(Grid grid, IReadOnlyList<bool> sameRow, Point point)
    {
        var rows = Group(sameRow);
        if (rows.Count == 0)
            return -1;

        var rowIndex = rows.Count - 1;
        var top = 0d;
        for (var index = 0; index < rows.Count; index++)
        {
            var height = RowHeight(grid, index);
            if (point.Y < top + height)
            {
                rowIndex = index;
                break;
            }

            top += height;
        }

        var row = rows[rowIndex];
        var widths = ColumnPixels(grid, row.Count);
        var x = 0d;
        for (var slot = 0; slot < row.Count; slot++)
        {
            var span = widths[slot];
            if (point.X < x + span || slot == row.Count - 1)
                return row[slot];

            x += span;
        }

        return row[0];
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

    private static void SetPairColumns(Grid grid, int slots)
    {
        if (slots < 1)
            slots = 1;

        grid.ColumnDefinitions.Clear();
        for (var slot = 0; slot < slots; slot++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(LabelWidth) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }
    }

    private static List<List<int>> Group(IReadOnlyList<bool> sameRow)
    {
        var rows = new List<List<int>>();
        for (var index = 0; index < sameRow.Count; index++)
        {
            if (sameRow[index] && rows.Count > 0)
                rows[rows.Count - 1].Add(index);
            else
                rows.Add(new List<int> { index });
        }

        return rows;
    }

    private static double EditorSpan(FrameworkElement editor)
    {
        var width = editor.Width;
        if (double.IsNaN(width) || double.IsInfinity(width) || width <= 0)
            return 0;

        return width;
    }

    private static double RowHeight(Grid grid, int index)
    {
        if (index < 0 || index >= grid.RowDefinitions.Count)
            return Step;

        var height = grid.RowDefinitions[index].Height;
        if (!height.IsAbsolute || height.Value <= 0)
            return Step;

        return height.Value;
    }

    private static double[] ColumnPixels(Grid grid, int slots)
    {
        var pixels = new double[Math.Max(slots, 1)];
        if (slots <= 0)
            return pixels;

        var width = grid.ActualWidth;
        if (double.IsNaN(width) || width <= 0)
            width = 0;

        var labels = slots * LabelWidth;
        var star = Math.Max(0, width - labels) / slots;
        for (var slot = 0; slot < slots; slot++)
            pixels[slot] = LabelWidth + star;

        return pixels;
    }

    private static void EnsureSameRow()
    {
        if (_sameReady)
            return;

        try
        {
            var stored = new AppPreference().Read(SameRowKey).Value ?? "";
            if (!_sameDirty)
                ReadSameRow(stored);

            _sameReady = true;
            if (_sameDirty)
                SaveSameRow();
            else
                _sameSaved = FormatSameRow();
        }
        catch (InvalidOperationException error) when (error.Message == "Preference is missing.")
        {
            _sameReady = true;
            if (_sameDirty)
                SaveSameRow();
            else
                _sameSaved = FormatSameRow();
        }
        catch (Exception error) when (StoreFault(error))
        {
        }
    }

    private static void SaveSameRow()
    {
        var text = FormatSameRow();
        if (string.Equals(text, _sameSaved, StringComparison.Ordinal))
        {
            _sameDirty = false;
            _sameReady = true;
            return;
        }

        try
        {
            new AppPreference().Write(new Preference
            {
                Key = SameRowKey,
                Value = text
            });
            _sameSaved = text;
            _sameDirty = false;
            _sameReady = true;
        }
        catch (Exception error) when (StoreFault(error))
        {
        }
    }

    private static void ReadSameRow(string stored)
    {
        SameRows.Clear();
        if (string.IsNullOrEmpty(stored))
            return;

        foreach (var line in stored.Split('\n'))
        {
            var key = line.EndsWith('\r') ? line[..^1] : line;
            if (key.Length == 0)
                continue;

            SameRows.Add(key);
        }
    }

    private static string FormatSameRow()
    {
        var keys = new List<string>(SameRows);
        keys.Sort(StringComparer.Ordinal);
        return string.Join("\n", keys);
    }

    private static bool StoreFault(Exception error)
    {
        return error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException;
    }

    internal readonly struct FieldSlot
    {
        internal FieldSlot(FrameworkElement caption, FrameworkElement editor, bool sameRow)
        {
            Caption = caption;
            Editor = editor;
            SameRow = sameRow;
        }

        internal FrameworkElement Caption { get; }

        internal FrameworkElement Editor { get; }

        internal bool SameRow { get; }
    }

    internal readonly struct FieldLayout
    {
        internal FieldLayout(int rows, double width)
        {
            Rows = rows;
            Width = width;
        }

        internal int Rows { get; }

        internal double Width { get; }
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
