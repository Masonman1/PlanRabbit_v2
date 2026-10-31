using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Workbench.Domain;

namespace Workbench.Editor;

public readonly record struct LegendRow(string Name, double Feet);

public static class Legend
{
    public const double Inset = 0.02;

    public const double FontMin = 8;

    public const double FontMax = 24;

    public const bool Burns = false;

    public static double ClampFont(double size)
    {
        if (!double.IsFinite(size) || size < FontMin)
            return FontMin;

        if (size > FontMax)
            return FontMax;

        return size;
    }

    // Default box sits inset 2 percent from the lower left of the page.
    public static Rect DefaultBox(double pageWidth, double pageHeight, double boxWidth, double boxHeight)
    {
        if (pageWidth <= 0 || pageHeight <= 0 || !double.IsFinite(pageWidth) || !double.IsFinite(pageHeight))
            return Rect.Empty;

        var width = boxWidth;
        var height = boxHeight;
        if (!double.IsFinite(width) || width < 1)
            width = 1;

        if (!double.IsFinite(height) || height < 1)
            height = 1;

        var x = pageWidth * Inset;
        var y = pageHeight - (pageHeight * Inset) - height;
        return new Rect(x, y, width, height);
    }
}

public partial class SheetView
{
    private readonly Dictionary<string, Rect> _legendBox = new();

    private bool _legendAttached;

    private bool _legendListening;

    private bool _legendDrag;

    private int _legendMark;

    private int _legendRowToken;

    private int _legendRowsToken = -1;

    private string _legendRowsPage = "";

    private IReadOnlyList<LegendRow> _legendRows = Array.Empty<LegendRow>();

    private double _legendFont = Legend.ClampFont(12);

    private Border? _legend;

    private TextBlock? _legendText;

    private Rect _legendPage;

    private Point _legendDragView;

    private Rect _legendDragPage;

    public double LegendFont
    {
        get => _legendFont;
        set
        {
            var next = Legend.ClampFont(value);
            if (next == _legendFont)
                return;

            _legendFont = next;
            _legendMark = 0;
            ShowLegend();
        }
    }

    public bool TryLegendBox(string? pageId, out Rect box)
    {
        if (pageId is not null && _legendBox.TryGetValue(pageId, out box))
            return true;

        box = Rect.Empty;
        return false;
    }

    public IReadOnlyList<LegendRow> LegendRows(string? pageId)
    {
        var rows = new List<LegendRow>();
        var id = pageId ?? "";
        var instances = LoadLegendInstances();
        if (instances is not null)
        {
            foreach (var instance in instances)
            {
                if (!IsLinear(instance))
                    continue;

                double length = 0;
                var onPage = false;
                foreach (var section in instance.Sections)
                {
                    if (!SectionOnPage(section, id))
                        continue;

                    onPage = true;
                    length += section.Length;
                }

                if (!onPage)
                    continue;

                rows.Add(new LegendRow(RowName(instance.Name), length));
            }

            return rows;
        }

        foreach (var section in Sections)
        {
            if (!SectionOnPage(section, id))
                continue;

            rows.Add(new LegendRow("Linear", section.Length));
        }

        return rows;
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        if (_legendAttached)
            return;

        _legendAttached = true;
        Loaded += OnLegendLoaded;
        if (IsLoaded)
            OnLegendLoaded(this, new RoutedEventArgs());
    }

    private void OnLegendLoaded(object sender, RoutedEventArgs e)
    {
        if (_legendListening)
            return;

        _legendListening = true;
        LayoutUpdated += OnLegendLayout;
        PreviewMouseLeftButtonUp += OnLegendMouseUp;
        ArmLegendToggle();
        ShowLegend();
    }

    private void OnLegendLayout(object? sender, EventArgs e)
    {
        if (_legendDrag)
            return;

        var mark = LegendMark();
        if (mark == _legendMark)
            return;

        _legendMark = mark;
        ShowLegend();
    }

    private void OnLegendMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_legendDrag || e.ChangedButton != MouseButton.Left)
            return;

        _legendRowToken++;
        _legendMark = 0;
        ShowLegend();
    }

    private void ShowLegend()
    {
        if (!_legendOn)
        {
            if (_legend is not null)
                _legend.Visibility = Visibility.Collapsed;

            return;
        }

        if (Content is not Grid grid)
            return;

        var pageWidth = _frameWidth;
        var pageHeight = _frameHeight;
        if ((pageWidth <= 0 || pageHeight <= 0) && _shown is not null)
        {
            pageWidth = _shown.PixelWidth;
            pageHeight = _shown.PixelHeight;
        }

        if (pageWidth <= 0 || pageHeight <= 0)
        {
            if (_legend is not null)
                _legend.Visibility = Visibility.Collapsed;

            return;
        }

        var pageId = LegendPageId();
        var rows = CurrentLegendRows(pageId);
        EnsureLegend(grid);
        if (_legend is null || _legendText is null)
            return;

        _legendText.FontSize = LegendFont;
        _legendText.Text = FormatLegend(rows);
        _legend.Visibility = Visibility.Visible;

        Rect pageBox;
        if (!string.IsNullOrEmpty(pageId) && _legendBox.TryGetValue(pageId, out var saved))
        {
            pageBox = saved;
        }
        else
        {
            _legend.Width = double.NaN;
            _legend.Height = double.NaN;
            _legend.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            ReadLegendView(out var scale, out _, out _);
            var viewWidth = _legend.DesiredSize.Width;
            var viewHeight = _legend.DesiredSize.Height;
            if (viewWidth < 32)
                viewWidth = 32;

            if (viewHeight < LegendFont + 10)
                viewHeight = LegendFont + 10;

            pageBox = Legend.DefaultBox(pageWidth, pageHeight, viewWidth / scale, viewHeight / scale);
            if (pageBox.IsEmpty)
                return;
        }

        PlaceLegend(pageBox);
    }

    private void EnsureLegend(Grid grid)
    {
        if (_legend is not null)
            return;

        _legendText = new TextBlock
        {
            Foreground = Brushes.Black,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Top
        };
        _legend = new Border
        {
            Background = Brushes.White,
            BorderBrush = Brushes.Black,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(4),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            ClipToBounds = true,
            Cursor = Cursors.SizeAll,
            Child = _legendText
        };
        // Overlay only. The legend is not drawn into the page TIFF.
        Panel.SetZIndex(_legend, 1);
        _legend.MouseLeftButtonDown += OnLegendDown;
        _legend.MouseMove += OnLegendMove;
        _legend.MouseLeftButtonUp += OnLegendUp;
        _legend.LostMouseCapture += OnLegendLostCapture;
        grid.Children.Add(_legend);
    }

    private void PlaceLegend(Rect pageBox)
    {
        if (_legend is null)
            return;

        var origin = LegendPageToView(pageBox.X, pageBox.Y);
        var far = LegendPageToView(pageBox.Right, pageBox.Bottom);
        _legend.Width = Math.Max(1, far.X - origin.X);
        _legend.Height = Math.Max(1, far.Y - origin.Y);
        var margin = new Thickness(origin.X, origin.Y, 0, 0);
        if (_legend.Margin != margin)
            _legend.Margin = margin;

        _legendPage = pageBox;
    }

    private void OnLegendDown(object sender, MouseButtonEventArgs e)
    {
        if (_legend is null || e.ChangedButton != MouseButton.Left)
            return;

        _legendDrag = true;
        _legendDragView = e.GetPosition(this);
        _legendDragPage = _legendPage;
        _legend.CaptureMouse();
        e.Handled = true;
    }

    private void OnLegendMove(object sender, MouseEventArgs e)
    {
        if (!_legendDrag || e.LeftButton != MouseButtonState.Pressed)
            return;

        var view = e.GetPosition(this);
        ReadLegendView(out var scale, out _, out _);
        var page = new Rect(
            _legendDragPage.X + ((view.X - _legendDragView.X) / scale),
            _legendDragPage.Y + ((view.Y - _legendDragView.Y) / scale),
            _legendDragPage.Width,
            _legendDragPage.Height);
        PlaceLegend(page);
        e.Handled = true;
    }

    private void OnLegendUp(object sender, MouseButtonEventArgs e)
    {
        if (!_legendDrag || e.ChangedButton != MouseButton.Left)
            return;

        FinishLegendDrag();
        e.Handled = true;
    }

    private void OnLegendLostCapture(object sender, MouseEventArgs e)
    {
        if (!_legendDrag)
            return;

        FinishLegendDrag();
    }

    private void FinishLegendDrag()
    {
        _legendDrag = false;
        if (_legend is not null && _legend.IsMouseCaptured)
            _legend.ReleaseMouseCapture();

        var pageId = LegendPageId();
        if (string.IsNullOrEmpty(pageId) || _legendPage == _legendDragPage)
            return;

        _legendBox[pageId] = _legendPage;
        _legendMark = 0;
    }

    private IReadOnlyList<LegendRow> CurrentLegendRows(string pageId)
    {
        if (_legendRowsToken == _legendRowToken && _legendRowsPage == pageId)
            return _legendRows;

        _legendRowsToken = _legendRowToken;
        _legendRowsPage = pageId;
        _legendRows = LegendRows(pageId);
        return _legendRows;
    }

    private int LegendMark()
    {
        ReadLegendView(out var scale, out var offsetX, out var offsetY);
        var pageId = LegendPageId();
        var hash = new HashCode();
        hash.Add(pageId);
        hash.Add(_frameWidth);
        hash.Add(_frameHeight);
        hash.Add(scale);
        hash.Add(offsetX);
        hash.Add(offsetY);
        hash.Add(_legendFont);
        hash.Add(_legendRowToken);
        if (_legendBox.TryGetValue(pageId, out var box))
        {
            hash.Add(box.X);
            hash.Add(box.Y);
            hash.Add(box.Width);
            hash.Add(box.Height);
        }

        return hash.ToHashCode();
    }

    private IReadOnlyList<GeometryInstance>? LoadLegendInstances()
    {
        if (_geometryStore is null)
            return null;

        try
        {
            return _geometryStore.LoadJob();
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or System.Data.Common.DbException
            or NullReferenceException)
        {
            return null;
        }
    }

    private Point LegendPageToView(double x, double y)
    {
        if (_pageImage?.RenderTransform is Transform transform)
        {
            var view = transform.Transform(new Point(x, y));
            if (double.IsFinite(view.X) && double.IsFinite(view.Y))
                return view;
        }

        ReadLegendView(out var scale, out var offsetX, out var offsetY);
        return new Point((x * scale) + offsetX, (y * scale) + offsetY);
    }

    private void ReadLegendView(out double scale, out double offsetX, out double offsetY)
    {
        scale = 1;
        offsetX = 0;
        offsetY = 0;
        if (_pageImage?.RenderTransform is TransformGroup group
            && group.Children.Count >= 2
            && group.Children[0] is ScaleTransform item
            && group.Children[1] is TranslateTransform move
            && item.ScaleX > 0
            && double.IsFinite(item.ScaleX))
        {
            scale = item.ScaleX;
            offsetX = move.X;
            offsetY = move.Y;
            return;
        }

        if (_view.Scale > 0 && double.IsFinite(_view.Scale))
        {
            scale = _view.Scale;
            offsetX = _view.OffsetX;
            offsetY = _view.OffsetY;
        }
    }

    private string LegendPageId()
    {
        if (!string.IsNullOrEmpty(LastPage.ShownPageId))
            return LastPage.ShownPageId;

        return LegendPageIdFromPlace(_openPlace);
    }

    private static string LegendPageIdFromPlace(string? place)
    {
        if (string.IsNullOrEmpty(place))
            return "";

        var split = place.IndexOf('\n');
        if (split <= 0)
            return "";

        return place.Substring(0, split);
    }

    private static bool SectionOnPage(GeometrySection section, string pageId)
    {
        if (string.IsNullOrEmpty(pageId) || string.IsNullOrEmpty(section.PageId))
            return true;

        return section.PageId == pageId;
    }

    private static bool IsLinear(GeometryInstance instance)
    {
        return IsLinearToken(instance.Type) || IsLinearToken(instance.ToolId);
    }

    private static bool IsLinearToken(string? value)
    {
        return string.Equals(value, "linear", StringComparison.OrdinalIgnoreCase);
    }

    private static string RowName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "Linear";

        return name.Trim();
    }

    private static string FormatLegend(IReadOnlyList<LegendRow> rows)
    {
        if (rows.Count == 0)
            return "";

        var lines = new string[rows.Count];
        for (var i = 0; i < rows.Count; i++)
        {
            var name = string.IsNullOrWhiteSpace(rows[i].Name) ? "Linear" : rows[i].Name.Trim();
            var length = rows[i].Feet.ToString("0.##", CultureInfo.InvariantCulture);
            lines[i] = name + "  " + length;
        }

        return string.Join('\n', lines);
    }
}
