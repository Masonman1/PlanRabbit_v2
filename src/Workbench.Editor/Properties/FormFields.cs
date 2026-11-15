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

    private const string GapKey = "form-label-gap";

    private const string LeadingKey = "form-leading-gap";

    private const string ExtentKey = "form-grid";

    private const string PointKey = "form-field-xy";

    private const double DefaultExtentWidth = 440;

    private const double DefaultExtentHeight = 320;

    private static readonly Dictionary<string, double> Widths = new(StringComparer.Ordinal);

    private static readonly Dictionary<string, double> Heights = new(StringComparer.Ordinal);

    private static readonly Dictionary<string, double> Gaps = new(StringComparer.Ordinal);

    private static readonly Dictionary<string, double> Leading = new(StringComparer.Ordinal);

    private static readonly Dictionary<string, FieldPoint> Points = new(StringComparer.Ordinal);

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

    private static bool _pointReady;

    private static bool _pointDirty;

    private static string _pointSaved = "";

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

    internal static void SetPosition(string key, double x, double y)
    {
        if (string.IsNullOrEmpty(key))
            return;

        EnsurePoint();
        var snappedX = Clamp(SnapGap(x), ExtentWidth());
        var snappedY = Clamp(SnapGap(y), ExtentHeight());
        if (Points.TryGetValue(key, out var stored) && stored.X == snappedX && stored.Y == snappedY)
            return;

        Points[key] = new FieldPoint(snappedX, snappedY);
        _pointDirty = true;
        SavePoint();
    }

    internal static bool TryPosition(string key, out double x, out double y)
    {
        x = 0;
        y = 0;
        if (string.IsNullOrEmpty(key))
            return false;

        EnsurePoint();
        if (!Points.TryGetValue(key, out var point))
            return false;

        x = point.X;
        y = point.Y;
        return true;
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

    internal static void ApplyPlace(FrameworkElement caption, FrameworkElement editor, string key)
    {
        var x = 0d;
        var y = 0d;
        if (!string.IsNullOrEmpty(key))
            TryPosition(key, out x, out y);

        var lead = CurrentLeading(key);
        var label = LabelSpan(caption, key);
        caption.Width = label;
        caption.HorizontalAlignment = HorizontalAlignment.Left;
        caption.VerticalAlignment = VerticalAlignment.Top;
        caption.Margin = new Thickness(x + lead, y, 0, 0);
        editor.HorizontalAlignment = HorizontalAlignment.Left;
        editor.VerticalAlignment = VerticalAlignment.Top;
        editor.Margin = new Thickness(x + lead + label, y, 0, 0);
        caption.Visibility = Visibility.Visible;
        editor.Visibility = Visibility.Visible;
        Grid.SetRow(caption, 0);
        Grid.SetColumn(caption, 0);
        Grid.SetRow(editor, 0);
        Grid.SetColumn(editor, 0);
        Grid.SetColumnSpan(caption, 1);
        Grid.SetColumnSpan(editor, 1);
    }

    internal static void ApplySize(Control control, PropertyKey key)
    {
        if (string.IsNullOrEmpty(key.Key))
            return;

        control.Width = WidthOf(key.Key);
        control.HorizontalAlignment = HorizontalAlignment.Left;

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
        grid.RowDefinitions.Clear();
        grid.ColumnDefinitions.Clear();
        EnsurePoint();
        var next = 0d;
        foreach (var field in fields)
        {
            if (string.IsNullOrEmpty(field.Key) || !Points.ContainsKey(field.Key))
                continue;

            next = Math.Max(next, Below(Points[field.Key].Y, MeasuredHeight(field)));
        }

        foreach (var field in fields)
        {
            if (!string.IsNullOrEmpty(field.Key) && !Points.ContainsKey(field.Key))
            {
                SetPosition(field.Key, 0, next);
                if (Points.TryGetValue(field.Key, out var assigned))
                    next = Math.Max(next, Below(assigned.Y, MeasuredHeight(field)));
            }

            Adopt(grid, field.Caption);
            Adopt(grid, field.Editor);
            ApplyPlace(field.Caption, field.Editor, field.Key);
        }
    }

    private static double WidthOf(string key)
    {
        if (!string.IsNullOrEmpty(key) && Widths.TryGetValue(key, out var width))
            return width;

        var room = ExtentWidth() - LabelWidth;
        if (double.IsNaN(room) || double.IsInfinity(room) || room < Step)
            return Step;

        return Snap(room);
    }

    private static double MeasuredHeight(FieldSlot field)
    {
        var label = LabelSpan(field.Caption, field.Key);
        field.Caption.Measure(new Size(Math.Max(label, Step), double.PositiveInfinity));
        var editorWidth = field.Editor.Width;
        if (double.IsNaN(editorWidth) || double.IsInfinity(editorWidth) || editorWidth <= 0)
            editorWidth = WidthOf(field.Key);

        field.Editor.Measure(new Size(Math.Max(editorWidth, Step), double.PositiveInfinity));
        return Math.Max(field.Caption.DesiredSize.Height, field.Editor.DesiredSize.Height);
    }

    private static double Below(double y, double height)
    {
        var band = height;
        if (double.IsNaN(band) || double.IsInfinity(band) || band < Step)
            band = Step;

        return SnapUp(y + band + Step);
    }

    private static double Clamp(double value, double extent)
    {
        var limit = extent - Step;
        if (double.IsNaN(limit) || double.IsInfinity(limit) || limit <= 0)
            return 0;

        var max = Math.Floor((limit / Step) + 1e-9) * Step;
        if (value > max)
            return max;

        return value;
    }

    private static void Adopt(Grid grid, FrameworkElement element)
    {
        if (ReferenceEquals(element.Parent, grid))
            return;

        if (element.Parent is Panel panel)
            panel.Children.Remove(element);

        grid.Children.Add(element);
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

    private static void EnsurePoint()
    {
        if (_pointReady)
            return;

        try
        {
            var stored = new AppPreference().Read(PointKey).Value ?? "";
            if (!_pointDirty)
                ReadPoint(stored);

            _pointReady = true;
            if (_pointDirty)
                SavePoint();
            else
                _pointSaved = FormatPoint();
        }
        catch (InvalidOperationException error) when (error.Message == "Preference is missing.")
        {
            _pointReady = true;
            if (_pointDirty)
                SavePoint();
            else
                _pointSaved = FormatPoint();
        }
        catch (Exception error) when (StoreFault(error))
        {
        }
    }

    private static void SavePoint()
    {
        var text = FormatPoint();
        if (string.Equals(text, _pointSaved, StringComparison.Ordinal))
        {
            _pointDirty = false;
            _pointReady = true;
            return;
        }

        try
        {
            new AppPreference().Write(new Preference
            {
                Key = PointKey,
                Value = text
            });
            _pointSaved = text;
            _pointDirty = false;
            _pointReady = true;
        }
        catch (Exception error) when (StoreFault(error))
        {
        }
    }

    private static void ReadPoint(string stored)
    {
        Points.Clear();
        if (string.IsNullOrEmpty(stored))
            return;

        foreach (var line in stored.Split('\n'))
        {
            var text = line.EndsWith('\r') ? line[..^1] : line;
            var splitY = text.LastIndexOf('|');
            if (splitY <= 0 || splitY >= text.Length - 1)
                continue;

            var splitX = text.LastIndexOf('|', splitY - 1);
            if (splitX <= 0)
                continue;

            var key = text[..splitX];
            if (key.Length == 0)
                continue;

            if (!double.TryParse(text[(splitX + 1)..splitY], NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
                || !double.IsFinite(x))
                continue;

            if (!double.TryParse(text[(splitY + 1)..], NumberStyles.Float, CultureInfo.InvariantCulture, out var y)
                || !double.IsFinite(y))
                continue;

            Points[key] = new FieldPoint(Clamp(SnapGap(x), ExtentWidth()), Clamp(SnapGap(y), ExtentHeight()));
        }
    }

    private static string FormatPoint()
    {
        var keys = new List<string>(Points.Keys);
        keys.Sort(StringComparer.Ordinal);
        var lines = new List<string>(keys.Count);
        foreach (var key in keys)
        {
            var point = Points[key];
            lines.Add(key
                + "|"
                + point.X.ToString(CultureInfo.InvariantCulture)
                + "|"
                + point.Y.ToString(CultureInfo.InvariantCulture));
        }

        return string.Join("\n", lines);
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
        internal FieldSlot(string key, FrameworkElement caption, FrameworkElement editor)
        {
            Key = key ?? "";
            Caption = caption;
            Editor = editor;
        }

        internal string Key { get; }

        internal FrameworkElement Caption { get; }

        internal FrameworkElement Editor { get; }
    }

    private readonly struct FieldPoint
    {
        internal FieldPoint(double x, double y)
        {
            X = x;
            Y = y;
        }

        internal double X { get; }

        internal double Y { get; }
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
