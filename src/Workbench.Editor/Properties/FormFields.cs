using System.Data.Common;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

internal static class FormFields
{
    internal const double Step = 8;

    internal const double LabelWidth = 160;

    internal const double MemoHeight = 64;

    private static readonly Thickness RowGap = new(0, 0, 0, Step);

    private const string SameRowKey = "form-same-row";

    private const string GapKey = "form-label-gap";

    private const string LeadingKey = "form-leading-gap";

    private const string ExtentKey = "form-grid";

    private const double DefaultExtentWidth = 440;

    private const double DefaultExtentHeight = 320;

    private static readonly Dictionary<string, double> Widths = new(StringComparer.Ordinal);

    private static readonly Dictionary<string, double> Heights = new(StringComparer.Ordinal);

    private static readonly Dictionary<string, double> Gaps = new(StringComparer.Ordinal);

    private static readonly Dictionary<string, double> Leading = new(StringComparer.Ordinal);

    private static readonly HashSet<string> SameRows = new(StringComparer.Ordinal);

    private static bool _sameReady;

    private static bool _sameDirty;

    private static string _sameSaved = "";

    private static bool _gapReady;

    private static bool _gapDirty;

    private static string _gapSaved = "";

    private static bool _leadingReady;

    private static bool _leadingDirty;

    private static string _leadingSaved = "";

    private static double _extentWidth = DefaultExtentWidth;

    private static double _extentHeight = DefaultExtentHeight;

    private static bool _extentReady;

    private static bool _extentDirty;

    private static string _extentSaved = "";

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

    internal static void SetGap(string key, double gap)
    {
        if (string.IsNullOrEmpty(key))
            return;

        EnsureGap();
        var snapped = SnapGap(gap);
        if (Gaps.TryGetValue(key, out var stored) && stored == snapped)
            return;

        Gaps[key] = snapped;
        _gapDirty = true;
        SaveGap();
    }

    internal static void SetLeading(string key, double gap)
    {
        if (string.IsNullOrEmpty(key))
            return;

        EnsureLeading();
        var snapped = SnapGap(gap);
        if (Leading.TryGetValue(key, out var stored) && stored == snapped)
            return;

        Leading[key] = snapped;
        _leadingDirty = true;
        SaveLeading();
    }

    internal static void SetExtent(double width, double height)
    {
        EnsureExtent();
        var snappedWidth = Snap(width);
        var snappedHeight = Snap(height);
        if (_extentWidth == snappedWidth && _extentHeight == snappedHeight)
            return;

        _extentWidth = snappedWidth;
        _extentHeight = snappedHeight;
        _extentDirty = true;
        SaveExtent();
    }

    internal static double ExtentWidth()
    {
        EnsureExtent();
        return _extentWidth;
    }

    internal static double ExtentHeight()
    {
        EnsureExtent();
        return _extentHeight;
    }

    internal static void ApplyExtent(FrameworkElement element)
    {
        element.Width = ExtentWidth();
        element.Height = ExtentHeight();
    }

    internal static double CurrentGap(FrameworkElement caption, string key)
    {
        EnsureGap();
        if (!string.IsNullOrEmpty(key) && Gaps.TryGetValue(key, out var stored))
            return stored;

        var text = SnapUp(TextWidth(caption));
        var column = caption.Width;
        if (double.IsNaN(column) || double.IsInfinity(column) || column <= 0)
            column = Math.Max(LabelWidth, text);

        return Math.Max(0, column - text);
    }

    internal static double LabelSpan(FrameworkElement caption, string key)
    {
        EnsureGap();
        var text = SnapUp(TextWidth(caption));
        if (!string.IsNullOrEmpty(key) && Gaps.TryGetValue(key, out var gap))
            return text + gap;

        return Math.Max(LabelWidth, text);
    }

    internal static double CurrentLeading(string key)
    {
        EnsureLeading();
        if (!string.IsNullOrEmpty(key) && Leading.TryGetValue(key, out var stored))
            return stored;

        return 0;
    }

    internal static double ApplyLeading(FrameworkElement caption, string key, bool shares)
    {
        var lead = shares ? CurrentLeading(key) : 0;
        caption.Margin = new Thickness(lead, 0, 0, Step);
        return lead;
    }

    internal static void UseWidth(FrameworkElement editor)
    {
        if (editor.Parent is not Grid grid)
            return;

        var column = Grid.GetColumn(editor);
        if (column < 0 || column >= grid.ColumnDefinitions.Count)
            return;

        grid.ColumnDefinitions[column].Width = EditorColumn(editor).Width;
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

    internal static double SnapGap(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value) || value <= 0)
            return 0;

        return Math.Round(value / Step, MidpointRounding.AwayFromZero) * Step;
    }

    internal static void Place(Grid grid, IReadOnlyList<FieldSlot> fields)
    {
        ClearRows(grid);
        if (fields.Count == 0)
            return;

        var flags = new bool[fields.Count];
        for (var index = 0; index < fields.Count; index++)
            flags[index] = fields[index].SameRow;

        var rows = Group(flags);
        foreach (var row in rows)
        {
            var band = 0d;
            var rowGrid = new FieldRow();
            foreach (var index in row)
            {
                var field = fields[index];
                var label = LabelSpan(field.Caption, field.Key);
                field.Caption.Width = label;
                field.Caption.HorizontalAlignment = HorizontalAlignment.Left;
                var slot = rowGrid.ColumnDefinitions.Count / 2;
                ApplyLeading(field.Caption, field.Key, slot > 0);
                field.Editor.Margin = RowGap;
                band = Math.Max(band, Band(field.Caption, field.Editor));
                rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                rowGrid.ColumnDefinitions.Add(EditorColumn(field.Editor));
                Adopt(rowGrid, field.Caption);
                Adopt(rowGrid, field.Editor);
                Grid.SetRow(field.Caption, 0);
                Grid.SetColumn(field.Caption, slot * 2);
                Grid.SetRow(field.Editor, 0);
                Grid.SetColumn(field.Editor, slot * 2 + 1);
                Grid.SetColumnSpan(field.Caption, 1);
                Grid.SetColumnSpan(field.Editor, 1);
                field.Caption.Visibility = Visibility.Visible;
                field.Editor.Visibility = Visibility.Visible;
            }

            var rowIndex = grid.RowDefinitions.Count;
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(SnapUp(band)) });
            grid.Children.Add(rowGrid);
            Grid.SetRow(rowGrid, rowIndex);
            Grid.SetColumn(rowGrid, 0);
        }
    }

    internal static int Hit(Grid grid, IReadOnlyList<bool> sameRow, Point point)
    {
        var rows = Group(sameRow);
        if (rows.Count == 0)
            return -1;

        var bands = new List<FieldRow>();
        foreach (var child in grid.Children)
        {
            if (child is FieldRow band)
                bands.Add(band);
        }

        if (bands.Count == 0)
            return -1;

        var limit = Math.Min(rows.Count, bands.Count);
        var rowIndex = limit - 1;
        var top = 0d;
        for (var index = 0; index < limit; index++)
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
        var widths = SlotPixels(bands[rowIndex], row.Count);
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
        var captionWidth = caption.Width;
        if (double.IsNaN(captionWidth) || double.IsInfinity(captionWidth) || captionWidth <= 0)
            captionWidth = LabelWidth;

        caption.Measure(new Size(captionWidth, double.PositiveInfinity));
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

    private static void ClearRows(Grid grid)
    {
        for (var index = grid.Children.Count - 1; index >= 0; index--)
        {
            if (grid.Children[index] is not FieldRow row)
                continue;

            row.Children.Clear();
            grid.Children.RemoveAt(index);
        }

        grid.RowDefinitions.Clear();
        grid.ColumnDefinitions.Clear();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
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

    private static ColumnDefinition EditorColumn(FrameworkElement editor)
    {
        var span = EditorSpan(editor);
        if (span > 0)
            return new ColumnDefinition { Width = new GridLength(span) };

        return new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) };
    }

    private static double[] SlotPixels(Grid band, int slots)
    {
        var pixels = new double[Math.Max(slots, 1)];
        if (slots <= 0 || band.ColumnDefinitions.Count == 0)
            return pixels;

        var stars = new bool[band.ColumnDefinitions.Count];
        var columns = new double[band.ColumnDefinitions.Count];
        var starCount = 0;
        var fixedWidth = 0d;
        for (var index = 0; index < band.ColumnDefinitions.Count; index++)
        {
            var length = band.ColumnDefinitions[index].Width;
            if (length.IsStar)
            {
                stars[index] = true;
                starCount++;
                continue;
            }

            columns[index] = length.IsAbsolute ? length.Value : ChildWidth(band, index);
            fixedWidth += columns[index];
        }

        var total = band.ActualWidth;
        if (double.IsNaN(total) || total <= 0)
        {
            if (band.Parent is FrameworkElement parent)
                total = parent.ActualWidth;
        }

        if (double.IsNaN(total) || total < fixedWidth)
            total = fixedWidth;

        var star = starCount == 0 ? 0 : Math.Max(0, total - fixedWidth) / starCount;
        for (var index = 0; index < columns.Length; index++)
        {
            if (stars[index])
                columns[index] = star;
        }

        for (var slot = 0; slot < slots && slot * 2 + 1 < columns.Length; slot++)
            pixels[slot] = columns[slot * 2] + columns[slot * 2 + 1];

        return pixels;
    }

    private static double ChildWidth(Grid band, int column)
    {
        foreach (var child in band.Children)
        {
            if (child is not FrameworkElement element || Grid.GetColumn(element) != column)
                continue;

            var width = element.Width;
            if (!double.IsNaN(width) && !double.IsInfinity(width) && width > 0)
                return width + element.Margin.Left + element.Margin.Right;

            if (element.DesiredSize.Width > 0)
                return element.DesiredSize.Width;
        }

        return LabelWidth;
    }

    private static double TextWidth(FrameworkElement caption)
    {
        var text = CaptionText(caption);
        if (text is null || string.IsNullOrEmpty(text.Text))
            return 0;

        var pixels = 1d;
        if (PresentationSource.FromVisual(text) is not null)
            pixels = VisualTreeHelper.GetDpi(text).PixelsPerDip;

        var formatted = new FormattedText(
            text.Text,
            CultureInfo.CurrentUICulture,
            text.FlowDirection,
            new Typeface(text.FontFamily, text.FontStyle, text.FontWeight, text.FontStretch),
            text.FontSize,
            Brushes.Black,
            pixels);
        var width = formatted.WidthIncludingTrailingWhitespace;
        if (double.IsNaN(width) || double.IsInfinity(width) || width < 0)
            return 0;

        return width;
    }

    private static TextBlock? CaptionText(FrameworkElement caption)
    {
        if (caption is TextBlock block)
            return block;

        if (caption is not Decorator decorator)
            return null;

        if (decorator.Child is TextBlock child)
            return child;

        if (decorator.Child is not Panel panel)
            return null;

        foreach (var item in panel.Children)
        {
            if (item is TextBlock nested)
                return nested;
        }

        return null;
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

    private static void EnsureGap()
    {
        if (_gapReady)
            return;

        try
        {
            var stored = new AppPreference().Read(GapKey).Value ?? "";
            if (!_gapDirty)
                ReadGap(stored);

            _gapReady = true;
            if (_gapDirty)
                SaveGap();
            else
                _gapSaved = FormatGap();
        }
        catch (InvalidOperationException error) when (error.Message == "Preference is missing.")
        {
            _gapReady = true;
            if (_gapDirty)
                SaveGap();
            else
                _gapSaved = FormatGap();
        }
        catch (Exception error) when (StoreFault(error))
        {
        }
    }

    private static void SaveGap()
    {
        var text = FormatGap();
        if (string.Equals(text, _gapSaved, StringComparison.Ordinal))
        {
            _gapDirty = false;
            _gapReady = true;
            return;
        }

        try
        {
            new AppPreference().Write(new Preference
            {
                Key = GapKey,
                Value = text
            });
            _gapSaved = text;
            _gapDirty = false;
            _gapReady = true;
        }
        catch (Exception error) when (StoreFault(error))
        {
        }
    }

    private static void ReadGap(string stored)
    {
        Gaps.Clear();
        if (string.IsNullOrEmpty(stored))
            return;

        foreach (var line in stored.Split('\n'))
        {
            var text = line.EndsWith('\r') ? line[..^1] : line;
            var split = text.LastIndexOf('|');
            if (split <= 0 || split >= text.Length - 1)
                continue;

            var key = text[..split];
            if (key.Length == 0)
                continue;

            if (!double.TryParse(text[(split + 1)..], NumberStyles.Float, CultureInfo.InvariantCulture, out var gap)
                || !double.IsFinite(gap))
                continue;

            Gaps[key] = SnapGap(gap);
        }
    }

    private static string FormatGap()
    {
        var keys = new List<string>(Gaps.Keys);
        keys.Sort(StringComparer.Ordinal);
        var lines = new List<string>(keys.Count);
        foreach (var key in keys)
            lines.Add(key + "|" + Gaps[key].ToString(CultureInfo.InvariantCulture));

        return string.Join("\n", lines);
    }

    private static void EnsureLeading()
    {
        if (_leadingReady)
            return;

        try
        {
            var stored = new AppPreference().Read(LeadingKey).Value ?? "";
            if (!_leadingDirty)
                ReadLeading(stored);

            _leadingReady = true;
            if (_leadingDirty)
                SaveLeading();
            else
                _leadingSaved = FormatLeading();
        }
        catch (InvalidOperationException error) when (error.Message == "Preference is missing.")
        {
            _leadingReady = true;
            if (_leadingDirty)
                SaveLeading();
            else
                _leadingSaved = FormatLeading();
        }
        catch (Exception error) when (StoreFault(error))
        {
        }
    }

    private static void SaveLeading()
    {
        var text = FormatLeading();
        if (string.Equals(text, _leadingSaved, StringComparison.Ordinal))
        {
            _leadingDirty = false;
            _leadingReady = true;
            return;
        }

        try
        {
            new AppPreference().Write(new Preference
            {
                Key = LeadingKey,
                Value = text
            });
            _leadingSaved = text;
            _leadingDirty = false;
            _leadingReady = true;
        }
        catch (Exception error) when (StoreFault(error))
        {
        }
    }

    private static void ReadLeading(string stored)
    {
        Leading.Clear();
        if (string.IsNullOrEmpty(stored))
            return;

        foreach (var line in stored.Split('\n'))
        {
            var text = line.EndsWith('\r') ? line[..^1] : line;
            var split = text.LastIndexOf('|');
            if (split <= 0 || split >= text.Length - 1)
                continue;

            var key = text[..split];
            if (key.Length == 0)
                continue;

            if (!double.TryParse(text[(split + 1)..], NumberStyles.Float, CultureInfo.InvariantCulture, out var gap)
                || !double.IsFinite(gap))
                continue;

            Leading[key] = SnapGap(gap);
        }
    }

    private static string FormatLeading()
    {
        var keys = new List<string>(Leading.Keys);
        keys.Sort(StringComparer.Ordinal);
        var lines = new List<string>(keys.Count);
        foreach (var key in keys)
            lines.Add(key + "|" + Leading[key].ToString(CultureInfo.InvariantCulture));

        return string.Join("\n", lines);
    }

    private static void EnsureExtent()
    {
        if (_extentReady)
            return;

        try
        {
            var stored = new AppPreference().Read(ExtentKey).Value ?? "";
            if (!_extentDirty)
                ReadExtent(stored);

            _extentReady = true;
            if (_extentDirty)
                SaveExtent();
            else
                _extentSaved = FormatExtent();
        }
        catch (InvalidOperationException error) when (error.Message == "Preference is missing.")
        {
            _extentReady = true;
            if (_extentDirty)
                SaveExtent();
            else
                _extentSaved = FormatExtent();
        }
        catch (Exception error) when (StoreFault(error))
        {
        }
    }

    private static void SaveExtent()
    {
        var text = FormatExtent();
        if (string.Equals(text, _extentSaved, StringComparison.Ordinal))
        {
            _extentDirty = false;
            _extentReady = true;
            return;
        }

        try
        {
            new AppPreference().Write(new Preference
            {
                Key = ExtentKey,
                Value = text
            });
            _extentSaved = text;
            _extentDirty = false;
            _extentReady = true;
        }
        catch (Exception error) when (StoreFault(error))
        {
        }
    }

    private static void ReadExtent(string stored)
    {
        var text = stored.EndsWith('\r') ? stored[..^1] : stored;
        var split = text.IndexOf('|');
        if (split <= 0 || split != text.LastIndexOf('|') || split >= text.Length - 1)
            return;

        if (!double.TryParse(text[..split], NumberStyles.Float, CultureInfo.InvariantCulture, out var width)
            || !double.IsFinite(width))
            return;

        if (!double.TryParse(text[(split + 1)..], NumberStyles.Float, CultureInfo.InvariantCulture, out var height)
            || !double.IsFinite(height))
            return;

        _extentWidth = Snap(width);
        _extentHeight = Snap(height);
    }

    private static string FormatExtent()
    {
        return _extentWidth.ToString(CultureInfo.InvariantCulture)
            + "|"
            + _extentHeight.ToString(CultureInfo.InvariantCulture);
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
        internal FieldSlot(string key, FrameworkElement caption, FrameworkElement editor, bool sameRow)
        {
            Key = key ?? "";
            Caption = caption;
            Editor = editor;
            SameRow = sameRow;
        }

        internal string Key { get; }

        internal FrameworkElement Caption { get; }

        internal FrameworkElement Editor { get; }

        internal bool SameRow { get; }
    }

    private sealed class FieldRow : Grid
    {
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
