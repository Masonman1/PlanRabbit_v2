using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace Workbench.Editor;

internal static partial class FormFields
{
    internal const double Step = 8;

    internal const double LabelWidth = 160;

    internal const double MemoHeight = 64;

    private static readonly Thickness ContentMargin = new(12);

    private static Thickness _inset;

    private static bool _insetReady;

    private static readonly HashSet<string> Memos = new(StringComparer.Ordinal);

    private static readonly Dictionary<FrameworkElement, ChromeRequest> Chrome = new();

    private static ControlTemplate? _handle;

    internal static void MarkMemo(string key)
    {
        if (!string.IsNullOrEmpty(key))
            Memos.Add(key);
    }

    internal static void ApplyExtent(FrameworkElement element, FormSheet sheet)
    {
        element.Width = sheet.ExtentWidth();
        element.Height = sheet.ExtentHeight();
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
            Width = FormSheet.DefaultWidth,
            Height = FormSheet.DefaultHeight,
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

    internal static double CurrentGap(FrameworkElement caption, string key, FormSheet sheet)
    {
        if (sheet.TryGap(key, out var stored))
            return stored;

        var text = LabelBody(caption);
        return Math.Max(0, Math.Max(LabelWidth, text) - text);
    }

    internal static double LabelSpan(FrameworkElement caption, string key, FormSheet sheet)
    {
        return LabelBody(caption) + CurrentGap(caption, key, sheet);
    }

    internal static double CurrentLeading(string key, FormSheet sheet)
    {
        if (sheet.TryLeading(key, out var stored))
            return stored;

        return 0;
    }

    internal static void ApplyPlace(FrameworkElement caption, FrameworkElement editor, string key, FormSheet sheet)
    {
        var x = 0d;
        var y = 0d;
        if (!string.IsNullOrEmpty(key))
            sheet.TryPosition(key, out x, out y);

        var lead = CurrentLeading(key, sheet);
        var body = LabelBody(caption);
        var span = body + CurrentGap(caption, key, sheet);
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
        ApplySize(editor, key, sheet);
        EnsureChrome(caption, editor, key, sheet);
    }

    internal static void ApplySize(FrameworkElement control, string key)
    {
        ApplySize(control, key, new FormSheet(new List<AdvancedTree.AdvancedRow>(), "", ""));
    }

    internal static void ApplySize(FrameworkElement control, string key, FormSheet sheet)
    {
        if (string.IsNullOrEmpty(key))
            return;

        control.Width = WidthOf(key, sheet);
        control.HorizontalAlignment = HorizontalAlignment.Left;
        if (!Memos.Contains(key))
            return;

        control.MinHeight = 0;
        control.Height = CurrentHeight(key, sheet);
        control.VerticalAlignment = VerticalAlignment.Top;
    }

    internal static double CurrentHeight(string key, FormSheet sheet)
    {
        if (sheet.TryHeight(key, out var height))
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

    internal static void Place(Grid grid, IReadOnlyList<FieldSlot> fields, FormSheet sheet)
    {
        grid.RowDefinitions.Clear();
        grid.ColumnDefinitions.Clear();
        foreach (var field in fields)
            ApplySize(field.Editor, field.Key, sheet);

        var next = 0d;
        foreach (var field in fields)
        {
            if (string.IsNullOrEmpty(field.Key) || !sheet.TryPosition(field.Key, out _, out var y))
                continue;

            next = Math.Max(next, Below(y, MeasuredHeight(field, sheet)));
        }

        foreach (var field in fields)
        {
            if (!string.IsNullOrEmpty(field.Key) && !sheet.TryPosition(field.Key, out _, out _))
            {
                sheet.SetPosition(field.Key, 0, next);
                if (sheet.TryPosition(field.Key, out _, out var assigned))
                    next = Math.Max(next, Below(assigned, MeasuredHeight(field, sheet)));
            }

            Adopt(grid, field.Caption);
            Adopt(grid, field.Editor);
            ApplyPlace(field.Caption, field.Editor, field.Key, sheet);
        }
    }

    private static double WidthOf(string key, FormSheet sheet)
    {
        if (sheet.TryWidth(key, out var width))
            return width;

        var room = sheet.ExtentWidth() - LabelWidth;
        if (double.IsNaN(room) || double.IsInfinity(room) || room < Step)
            return Step;

        return Snap(room);
    }

    private static double MeasuredHeight(FieldSlot field, FormSheet sheet)
    {
        var label = LabelSpan(field.Caption, field.Key, sheet);
        field.Caption.Measure(new Size(Math.Max(label, Step), double.PositiveInfinity));
        var editorWidth = field.Editor.Width;
        if (double.IsNaN(editorWidth) || double.IsInfinity(editorWidth) || editorWidth <= 0)
            editorWidth = WidthOf(field.Key, sheet);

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

    internal static double Clamp(double value, double extent)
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

    private static double CurrentWidth(string key, FormSheet sheet)
    {
        if (sheet.TryWidth(key, out var width))
            return width;

        return WidthOf(key, sheet);
    }

    private static double DragHeight(string key, double origin, double delta, FormSheet sheet)
    {
        var snapped = Snap(origin + delta);
        if (!sheet.TryPosition(key, out _, out var top))
            top = 0;

        var limit = sheet.ExtentHeight() - top - Step;
        if (double.IsNaN(limit) || double.IsInfinity(limit) || limit < Step)
            return Step;

        var max = Math.Floor((limit / Step) + 1e-9) * Step;
        if (max < Step)
            return Step;

        if (snapped > max)
            return max;

        return snapped;
    }

    private static void EnsureChrome(
        FrameworkElement caption,
        FrameworkElement editor,
        string key,
        FormSheet sheet)
    {
        if (BuilderOf(caption) is null)
            return;

        RequestChrome(caption, caption, editor, key, false, sheet);
        RequestChrome(editor, caption, editor, key, true, sheet);
    }

    private static void RequestChrome(
        FrameworkElement adorned,
        FrameworkElement caption,
        FrameworkElement editor,
        string key,
        bool field,
        FormSheet sheet)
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
        request.Sheet = sheet;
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

        internal FormSheet Sheet = null!;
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
            Begin(CurrentLeading(_request.Key, _request.Sheet));
        }

        private void LeadingDelta(object sender, DragDeltaEventArgs e)
        {
            _request.Sheet.SetLeading(_request.Key, _start + ShiftX());
            ApplyPlace(_request.Caption, _request.Editor, _request.Key, _request.Sheet);
            Follow();
        }

        private void GapStarted(object sender, DragStartedEventArgs e)
        {
            Begin(CurrentGap(_request.Caption, _request.Key, _request.Sheet));
        }

        private void GapDelta(object sender, DragDeltaEventArgs e)
        {
            _request.Sheet.SetGap(_request.Key, _start + ShiftX());
            ApplyPlace(_request.Caption, _request.Editor, _request.Key, _request.Sheet);
            Follow();
        }

        private void WidthStarted(object sender, DragStartedEventArgs e)
        {
            Begin(CurrentWidth(_request.Key, _request.Sheet));
        }

        private void WidthDelta(object sender, DragDeltaEventArgs e)
        {
            var width = Snap(_start + ShiftX());
            _request.Sheet.SetWidth(_request.Key, width);
            ApplySize(_request.Editor, _request.Key, _request.Sheet);
            Follow();
        }

        private void HeightStarted(object sender, DragStartedEventArgs e)
        {
            Begin(CurrentHeight(_request.Key, _request.Sheet));
        }

        private void HeightDelta(object sender, DragDeltaEventArgs e)
        {
            var height = DragHeight(_request.Key, _start, ShiftY(), _request.Sheet);
            _request.Sheet.SetHeight(_request.Key, height);
            ApplySize(_request.Editor, _request.Key, _request.Sheet);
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

}
