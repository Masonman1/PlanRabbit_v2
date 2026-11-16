using System.Data.Common;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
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

    private static readonly Thickness ContentMargin = new(12);

    private static Thickness _inset;

    private static bool _insetReady;

    private const string GapKey = "form-label-gap";

    private const string LeadingKey = "form-leading-gap";

    private const string ExtentKey = "form-grid";

    private const string PointKey = "form-field-xy";

    internal const string AdvancedButton = "form-button-advanced";

    internal const string OkButton = "form-button-ok";

    internal const string CancelButton = "form-button-cancel";

    private const double ButtonWidth = 80;

    private const double DefaultExtentWidth = 440;

    private const double DefaultExtentHeight = 320;

    private static readonly Dictionary<string, double> Widths = new(StringComparer.Ordinal);

    private static readonly Dictionary<string, double> Heights = new(StringComparer.Ordinal);

    private static readonly Dictionary<string, double> Gaps = new(StringComparer.Ordinal);

    private static readonly Dictionary<string, double> Leading = new(StringComparer.Ordinal);

    private static readonly Dictionary<string, FieldPoint> Points = new(StringComparer.Ordinal);

    private static readonly HashSet<string> Memos = new(StringComparer.Ordinal);

    private static readonly Dictionary<FrameworkElement, ChromeRequest> Chrome = new();

    private static ControlTemplate? _handle;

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

    private static double _buttonHeight;

    private static bool _buttonHeightReady;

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

        IsMemo(key);
        ApplySize(control, key.Key);
        return control;
    }

    internal static bool IsMemo(PropertyKey key)
    {
        var memo = string.Equals(key.ValueType, "memo", StringComparison.OrdinalIgnoreCase);
        if (memo && !string.IsNullOrEmpty(key.Key))
            Memos.Add(key.Key);

        return memo;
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

    internal static void ApplyPadding(FrameworkElement element)
    {
        element.Margin = element.Parent is Window ? ContentMargin : DialogInset();
    }

    private static Thickness DialogInset()
    {
        if (_insetReady)
            return _inset;

        _inset = MeasureInset();
        _insetReady = true;
        return _inset;
    }

    private static Thickness MeasureInset()
    {
        var content = new Grid { Margin = ContentMargin };
        var window = new Window
        {
            Width = DefaultExtentWidth,
            Height = DefaultExtentHeight,
            ResizeMode = ResizeMode.NoResize,
            Opacity = 0,
            ShowInTaskbar = false,
            ShowActivated = false,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -32000,
            Top = -32000,
            Content = content
        };
        window.Show();
        try
        {
            window.UpdateLayout();
            var handle = new WindowInteropHelper(window).Handle;
            GetWindowRect(handle, out var outer);
            var origin = content.PointToScreen(new Point(0, 0));
            var far = content.PointToScreen(new Point(content.ActualWidth, content.ActualHeight));
            var source = PresentationSource.FromVisual(window);
            if (source?.CompositionTarget is not { } target)
                throw new InvalidOperationException("Form padding is missing.");

            var fromDevice = target.TransformFromDevice;
            var near = fromDevice.Transform(new Point(origin.X - outer.Left, origin.Y - outer.Top));
            var edge = fromDevice.Transform(new Point(outer.Right - far.X, outer.Bottom - far.Y));
            return new Thickness(near.X, near.Y, edge.X, edge.Y);
        }
        finally
        {
            window.Close();
        }
    }

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hwnd, out WindowRect rect);

    private struct WindowRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    internal static double CurrentGap(FrameworkElement caption, string key)
    {
        EnsureGap();
        if (!string.IsNullOrEmpty(key) && Gaps.TryGetValue(key, out var stored))
            return stored;

        var text = LabelBody(caption);
        return Math.Max(0, Math.Max(LabelWidth, text) - text);
    }

    internal static double LabelSpan(FrameworkElement caption, string key)
    {
        return LabelBody(caption) + CurrentGap(caption, key);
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
        var body = LabelBody(caption);
        var span = body + CurrentGap(caption, key);
        caption.Width = body;
        caption.HorizontalAlignment = HorizontalAlignment.Left;
        caption.VerticalAlignment = VerticalAlignment.Top;
        caption.Margin = new Thickness(x + lead, y, 0, 0);
        editor.HorizontalAlignment = HorizontalAlignment.Left;
        editor.VerticalAlignment = VerticalAlignment.Top;
        editor.Margin = new Thickness(x + lead + span, y, 0, 0);
        caption.Visibility = Visibility.Visible;
        editor.Visibility = Visibility.Visible;
        Grid.SetRow(caption, 0);
        Grid.SetColumn(caption, 0);
        Grid.SetRow(editor, 0);
        Grid.SetColumn(editor, 0);
        Grid.SetColumnSpan(caption, 1);
        Grid.SetColumnSpan(editor, 1);
        ApplySize(editor, key);
        EnsureChrome(caption, editor, key);
    }

    internal static void ApplySize(FrameworkElement control, string key)
    {
        if (string.IsNullOrEmpty(key))
            return;

        control.Width = WidthOf(key);
        control.HorizontalAlignment = HorizontalAlignment.Left;
        if (!Memos.Contains(key))
            return;

        control.MinHeight = 0;
        control.Height = CurrentHeight(key);
        control.VerticalAlignment = VerticalAlignment.Top;
    }

    internal static double CurrentHeight(string key)
    {
        if (!string.IsNullOrEmpty(key) && Heights.TryGetValue(key, out var height))
            return height;

        return MemoHeight;
    }

    internal static Thumb Handle(Cursor cursor)
    {
        return new Thumb
        {
            Width = Step,
            Height = Step,
            Cursor = cursor,
            Focusable = false,
            Template = HandleTemplate()
        };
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
        foreach (var field in fields)
            ApplySize(field.Editor, field.Key);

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

    internal static void PlaceButtons(Grid grid, IReadOnlyList<ButtonSlot> buttons)
    {
        foreach (var button in buttons)
        {
            if (string.IsNullOrEmpty(button.Key))
                continue;

            if (button.Button.Parent is Panel panel)
                panel.Children.Remove(button.Button);

            Adopt(grid, button.Button);
            ApplyButton(button.Button, button.Key);
        }
    }

    internal static void ApplyButton(FrameworkElement button, string key)
    {
        EnsureButtons();
        var x = 0d;
        var y = 0d;
        TryPosition(key, out x, out y);
        button.Width = ButtonWidth;
        button.HorizontalAlignment = HorizontalAlignment.Left;
        button.VerticalAlignment = VerticalAlignment.Top;
        button.Margin = new Thickness(x, y, 0, 0);
        button.Visibility = Visibility.Visible;
        Grid.SetRow(button, 0);
        Grid.SetColumn(button, 0);
        Grid.SetColumnSpan(button, 1);
    }

    internal static double ButtonBand()
    {
        return MeasuredButtonHeight() + Step;
    }

    private static void EnsureButtons()
    {
        EnsurePoint();
        if (Points.ContainsKey(AdvancedButton)
            && Points.ContainsKey(OkButton)
            && Points.ContainsKey(CancelButton))
            return;

        var content = ContentSize();
        var height = MeasuredButtonHeight();
        var y = SnapInside(content.Height - height, height, content.Height);
        var span = ButtonWidth + Step;
        var cancel = SnapInside(content.Width - ButtonWidth, ButtonWidth, content.Width);
        var ok = SnapInside(cancel - span, ButtonWidth, content.Width);
        var advanced = SnapInside(ok - span, ButtonWidth, content.Width);
        if (!Points.ContainsKey(CancelButton))
            SetPosition(CancelButton, cancel, y);

        if (!Points.ContainsKey(OkButton))
            SetPosition(OkButton, ok, y);

        if (!Points.ContainsKey(AdvancedButton))
            SetPosition(AdvancedButton, advanced, y);
    }

    private static Size ContentSize()
    {
        EnsureExtent();
        var inset = DialogInset();
        var width = ExtentWidth() - inset.Left - inset.Right;
        var height = ExtentHeight() - inset.Top - inset.Bottom;
        if (double.IsNaN(width) || double.IsInfinity(width) || width < 0)
            width = 0;

        if (double.IsNaN(height) || double.IsInfinity(height) || height < 0)
            height = 0;

        return new Size(width, height);
    }

    private static double SnapInside(double origin, double size, double limit)
    {
        var snapped = SnapGap(origin);
        if (snapped + size > limit && snapped >= Step)
            snapped = SnapGap(snapped - Step);

        return snapped;
    }

    private static double MeasuredButtonHeight()
    {
        if (_buttonHeightReady)
            return _buttonHeight;

        var button = new Button
        {
            Content = "Advanced",
            Width = ButtonWidth
        };
        var host = new Window
        {
            Width = DefaultExtentWidth,
            Height = DefaultExtentHeight,
            ResizeMode = ResizeMode.NoResize,
            Opacity = 0,
            ShowInTaskbar = false,
            ShowActivated = false,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -32000,
            Top = -32000,
            Content = button
        };
        host.Show();
        try
        {
            host.UpdateLayout();
            var height = button.ActualHeight;
            if (double.IsNaN(height) || double.IsInfinity(height) || height < 1)
                height = button.DesiredSize.Height;

            if (double.IsNaN(height) || double.IsInfinity(height) || height < 1)
                throw new InvalidOperationException("Form button height is missing.");

            _buttonHeight = height;
            _buttonHeightReady = true;
            return height;
        }
        finally
        {
            host.Close();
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

    private static double LabelBody(FrameworkElement caption)
    {
        return SnapUp(TextWidth(caption));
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

    private static double CurrentWidth(string key)
    {
        if (!string.IsNullOrEmpty(key) && Widths.TryGetValue(key, out var width))
            return width;

        return WidthOf(key);
    }

    private static double DragHeight(string key, double origin, double delta)
    {
        var snapped = Snap(origin + delta);
        if (!TryPosition(key, out _, out var top))
            top = 0;

        var limit = ExtentHeight() - top - Step;
        if (double.IsNaN(limit) || double.IsInfinity(limit) || limit < Step)
            return Step;

        var max = Math.Floor((limit / Step) + 1e-9) * Step;
        if (max < Step)
            return Step;

        if (snapped > max)
            return max;

        return snapped;
    }

    private static void EnsureChrome(FrameworkElement caption, FrameworkElement editor, string key)
    {
        if (BuilderOf(caption) is null)
            return;

        RequestChrome(caption, caption, editor, key, false);
        RequestChrome(editor, caption, editor, key, true);
    }

    private static void RequestChrome(
        FrameworkElement adorned,
        FrameworkElement caption,
        FrameworkElement editor,
        string key,
        bool field)
    {
        if (!Chrome.TryGetValue(adorned, out var request))
        {
            request = new ChromeRequest();
            Chrome[adorned] = request;
        }

        request.Key = key ?? "";
        request.Caption = caption;
        request.Editor = editor;
        request.Field = field;
        adorned.Loaded -= ChromeLoaded;
        adorned.Loaded += ChromeLoaded;
        adorned.Unloaded -= ChromeUnloaded;
        adorned.Unloaded += ChromeUnloaded;
        if (adorned.IsLoaded)
            AttachChrome(adorned, request);
    }

    private static void ChromeLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement adorned)
            return;

        if (Chrome.TryGetValue(adorned, out var request))
            AttachChrome(adorned, request);
    }

    private static void ChromeUnloaded(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement adorned)
            return;

        adorned.Loaded -= ChromeLoaded;
        adorned.Unloaded -= ChromeUnloaded;
        Chrome.Remove(adorned);
        RemoveChrome(adorned);
    }

    private static void AttachChrome(FrameworkElement adorned, ChromeRequest request)
    {
        var layer = AdornerLayer.GetAdornerLayer(adorned);
        if (layer is null)
            return;

        var existing = layer.GetAdorners(adorned);
        if (existing is not null)
        {
            foreach (var adorner in existing)
            {
                if (adorner is HandleAdorner handle)
                {
                    handle.Retarget(request);
                    return;
                }
            }
        }

        layer.Add(new HandleAdorner(adorned, request));
    }

    private static void RemoveChrome(FrameworkElement adorned)
    {
        var layer = AdornerLayer.GetAdornerLayer(adorned);
        if (layer is null)
            return;

        var existing = layer.GetAdorners(adorned);
        if (existing is null)
            return;

        foreach (var adorner in existing)
        {
            if (adorner is not HandleAdorner handle)
                continue;

            handle.Release();
            layer.Remove(handle);
        }
    }

    private static void KeepLayout(DependencyObject element)
    {
        BuilderOf(element)?.KeepLayout();
    }

    private static FormBuilderView? BuilderOf(DependencyObject start)
    {
        for (DependencyObject? item = start; item is not null; item = LogicalTreeHelper.GetParent(item))
        {
            if (item is FormBuilderView builder)
                return builder;
        }

        return null;
    }

    private static MainWindow? OpenShell(DependencyObject element)
    {
        var window = Window.GetWindow(element);
        if (window is MainWindow main)
            return main;

        if (window?.Owner is MainWindow owner)
            return owner;

        return null;
    }

    private static void HoldWidth(DependencyObject element, string key, double width)
    {
        OpenShell(element)?.HoldFormWidth(key, width);
    }

    private static void HoldHeight(DependencyObject element, string key, double height)
    {
        OpenShell(element)?.HoldFormHeight(key, height);
    }

    private static ControlTemplate HandleTemplate()
    {
        if (_handle is not null)
            return _handle;

        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.BackgroundProperty, Brushes.DimGray);
        border.SetValue(Border.BorderBrushProperty, Brushes.Black);
        border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        _handle = new ControlTemplate(typeof(Thumb)) { VisualTree = border };
        return _handle;
    }

    private sealed class ChromeRequest
    {
        internal string Key = "";

        internal FrameworkElement Caption = null!;

        internal FrameworkElement Editor = null!;

        internal bool Field;
    }

    private sealed class HandleAdorner : Adorner
    {
        private readonly List<Thumb> _thumbs = new();

        private ChromeRequest _request;

        private Thumb? _down;

        private double _start;

        private Point _origin;

        private IInputElement? _space;

        internal HandleAdorner(FrameworkElement adorned, ChromeRequest request)
            : base(adorned)
        {
            _request = request;
            IsClipEnabled = false;
            IsHitTestVisible = true;
            var leading = Handle(Cursors.SizeWE);
            var gap = Handle(Cursors.SizeWE);
            var width = Handle(Cursors.SizeWE);
            if (request.Field)
            {
                gap.DragStarted += GapStarted;
                gap.DragDelta += GapDelta;
                gap.DragCompleted += DragFinished;
                width.DragStarted += WidthStarted;
                width.DragDelta += WidthDelta;
                width.DragCompleted += DragFinished;
                AddThumb(gap);
                AddThumb(width);
                if (Memos.Contains(request.Key))
                {
                    _down = Handle(Cursors.SizeNS);
                    _down.DragStarted += HeightStarted;
                    _down.DragDelta += HeightDelta;
                    _down.DragCompleted += DragFinished;
                    AddThumb(_down);
                }
            }
            else
            {
                leading.DragStarted += LeadingStarted;
                leading.DragDelta += LeadingDelta;
                leading.DragCompleted += DragFinished;
                gap.DragStarted += GapStarted;
                gap.DragDelta += GapDelta;
                gap.DragCompleted += DragFinished;
                AddThumb(leading);
                AddThumb(gap);
            }

            adorned.SizeChanged += OnSize;
        }

        internal void Retarget(ChromeRequest request)
        {
            _request = request;
        }

        internal void Release()
        {
            if (AdornedElement is FrameworkElement element)
                element.SizeChanged -= OnSize;
        }

        protected override int VisualChildrenCount => _thumbs.Count;

        protected override Visual GetVisualChild(int index)
        {
            return _thumbs[index];
        }

        protected override Geometry GetLayoutClip(Size layoutSlotSize)
        {
            var width = Math.Max(AdornedElement.RenderSize.Width, Step);
            var height = Math.Max(AdornedElement.RenderSize.Height, Step);
            return new RectangleGeometry(new Rect(-Step, -Step, width + (Step * 2), height + (Step * 2)));
        }

        protected override HitTestResult? HitTestCore(PointHitTestParameters hitTestParameters)
        {
            return null;
        }

        protected override Size MeasureOverride(Size constraint)
        {
            var box = new Size(Step, Step);
            foreach (var thumb in _thumbs)
                thumb.Measure(box);

            return new Size(
                Math.Max(0, AdornedElement.RenderSize.Width),
                Math.Max(0, AdornedElement.RenderSize.Height));
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            var width = AdornedElement.RenderSize.Width;
            var height = AdornedElement.RenderSize.Height;
            var mid = (height - Step) / 2;
            if (mid < 0)
                mid = 0;

            if (_request.Field)
            {
                _thumbs[0].Arrange(new Rect(-Step, mid, Step, Step));
                _thumbs[1].Arrange(new Rect(width, mid, Step, Step));
                if (_down is not null)
                {
                    var x = (width - Step) / 2;
                    if (x < 0)
                        x = 0;

                    _down.Arrange(new Rect(x, height, Step, Step));
                }
            }
            else
            {
                _thumbs[0].Arrange(new Rect(-Step, mid, Step, Step));
                _thumbs[1].Arrange(new Rect(width, mid, Step, Step));
            }

            return finalSize;
        }

        private void AddThumb(Thumb thumb)
        {
            _thumbs.Add(thumb);
            AddVisualChild(thumb);
            AddLogicalChild(thumb);
        }

        private void OnSize(object sender, SizeChangedEventArgs e)
        {
            InvalidateMeasure();
            InvalidateArrange();
        }

        private void LeadingStarted(object sender, DragStartedEventArgs e)
        {
            Begin(CurrentLeading(_request.Key));
        }

        private void LeadingDelta(object sender, DragDeltaEventArgs e)
        {
            SetLeading(_request.Key, _start + ShiftX());
            ApplyPlace(_request.Caption, _request.Editor, _request.Key);
            Follow();
        }

        private void GapStarted(object sender, DragStartedEventArgs e)
        {
            Begin(CurrentGap(_request.Caption, _request.Key));
        }

        private void GapDelta(object sender, DragDeltaEventArgs e)
        {
            SetGap(_request.Key, _start + ShiftX());
            ApplyPlace(_request.Caption, _request.Editor, _request.Key);
            Follow();
        }

        private void WidthStarted(object sender, DragStartedEventArgs e)
        {
            Begin(CurrentWidth(_request.Key));
        }

        private void WidthDelta(object sender, DragDeltaEventArgs e)
        {
            var width = Snap(_start + ShiftX());
            SetWidth(_request.Key, width);
            HoldWidth(AdornedElement, _request.Key, width);
            ApplySize(_request.Editor, _request.Key);
            Follow();
        }

        private void HeightStarted(object sender, DragStartedEventArgs e)
        {
            Begin(CurrentHeight(_request.Key));
        }

        private void HeightDelta(object sender, DragDeltaEventArgs e)
        {
            var height = DragHeight(_request.Key, _start, ShiftY());
            SetHeight(_request.Key, height);
            HoldHeight(AdornedElement, _request.Key, height);
            ApplySize(_request.Editor, _request.Key);
            Follow();
        }

        private void DragFinished(object sender, DragCompletedEventArgs e)
        {
            if (AdornedElement is not FrameworkElement element)
                return;

            BuilderOf(element)?.EndChrome();
        }

        private void Begin(double start)
        {
            _start = start;
            _space = Window.GetWindow(AdornedElement) ?? AdornedElement as IInputElement;
            if (_space is not null)
                _origin = Mouse.GetPosition(_space);

            if (AdornedElement is FrameworkElement element)
                BuilderOf(element)?.BeginChrome();
        }

        private void Follow()
        {
            if (AdornedElement is not FrameworkElement element)
                return;

            element.UpdateLayout();
            KeepLayout(element);
        }

        private double ShiftX()
        {
            if (_space is null)
                return 0;

            return Mouse.GetPosition(_space).X - _origin.X;
        }

        private double ShiftY()
        {
            if (_space is null)
                return 0;

            return Mouse.GetPosition(_space).Y - _origin.Y;
        }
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

    internal readonly struct ButtonSlot
    {
        internal ButtonSlot(string key, FrameworkElement button)
        {
            Key = key ?? "";
            Button = button;
        }

        internal string Key { get; }

        internal FrameworkElement Button { get; }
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
