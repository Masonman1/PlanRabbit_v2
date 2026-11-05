using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private const double MeasureCardGap = 16;

    private bool _measureHooked;

    private bool _measureOver;

    private bool _measureBusy;

    private Border? _measureCard;

    private TextBlock? _measureText;

    private Point _measureView;

    private Window? _measureWindow;

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        if (_measureHooked)
            return;

        _measureHooked = true;
        AddHandler(PreviewMouseMoveEvent, new MouseEventHandler(OnMeasureMove), true);
        AddHandler(MouseLeaveEvent, new MouseEventHandler(OnMeasureLeave), true);
        AddHandler(PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler(OnMeasureClick), true);
        AddHandler(MouseLeftButtonUpEvent, new MouseButtonEventHandler(OnMeasureClick), true);
        LayoutUpdated += OnMeasureLayout;
        Loaded += (_, _) => HookMeasureWindow();
        HookMeasureWindow();
    }

    private void HookMeasureWindow()
    {
        var window = Window.GetWindow(this);
        if (window is null || ReferenceEquals(window, _measureWindow))
            return;

        if (_measureWindow is not null)
            _measureWindow.PreviewKeyDown -= OnMeasureKey;

        _measureWindow = window;
        _measureWindow.PreviewKeyDown += OnMeasureKey;
    }

    private void OnMeasureMove(object sender, MouseEventArgs e)
    {
        _measureView = e.GetPosition(this);
        _measureOver = MeasureInside(_measureView);
        ShowMeasureCard();
    }

    private void OnMeasureClick(object sender, MouseButtonEventArgs e)
    {
        _measureView = e.GetPosition(this);
        _measureOver = MeasureInside(_measureView);
        ShowMeasureCard();
    }

    private void OnMeasureLeave(object sender, MouseEventArgs e)
    {
        _measureOver = false;
        ShowMeasureCard();
    }

    private void OnMeasureKey(object sender, KeyEventArgs e)
    {
        if (!_measureOver)
            return;

        ShowMeasureCard();
    }

    private void OnMeasureLayout(object? sender, EventArgs e)
    {
        if (!_measureOver)
            return;

        ShowMeasureCard();
    }

    private void ShowMeasureCard()
    {
        if (_measureBusy || Content is not Grid grid)
            return;

        _measureBusy = true;
        try
        {
            EnsureMeasureCard(grid);
            if (_measureCard is null || _measureText is null)
                return;

            if (!_measureOver || ArmedToolId != LinearToolId)
            {
                if (_measureCard.Visibility != Visibility.Collapsed)
                    _measureCard.Visibility = Visibility.Collapsed;

                return;
            }

            var text = MeasureCardText();
            var size = _measureCard.DesiredSize;
            if (_measureText.Text != text || size.Width <= 0 || size.Height <= 0)
            {
                _measureText.Text = text;
                _measureCard.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                size = _measureCard.DesiredSize;
            }

            var margin = MeasureOffset(_measureView, size);
            if (_measureCard.Visibility == Visibility.Visible
                && _measureText.Text == text
                && _measureCard.Margin == margin)
                return;

            _measureText.Text = text;
            _measureCard.Visibility = Visibility.Visible;
            _measureCard.Margin = margin;
        }
        finally
        {
            _measureBusy = false;
        }
    }

    private void EnsureMeasureCard(Grid grid)
    {
        if (_measureCard is not null)
            return;

        _measureText = new TextBlock
        {
            Foreground = Brushes.Black,
            VerticalAlignment = VerticalAlignment.Top
        };
        _measureCard = new Border
        {
            Background = Brushes.White,
            BorderBrush = Brushes.Black,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(4),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed,
            Child = _measureText
        };
        Panel.SetZIndex(_measureCard, 4);
        grid.Children.Add(_measureCard);
    }

    private string MeasureCardText()
    {
        var kind = DraftKind ?? "";
        var count = Draft.Points.Count.ToString(CultureInfo.InvariantCulture);
        var length = MeasureFeet(_measureView).ToString("0.##", CultureInfo.InvariantCulture);
        return kind + "\n" + count + "\n" + length;
    }

    private double MeasureFeet(Point view)
    {
        var section = new GeometrySection();
        foreach (var point in Draft.Points)
            section.Points.Add(point);

        if (Draft.Points.Count >= 1)
        {
            var page = ViewToPage(view);
            var end = MeasureEnd(page.X, page.Y);
            var last = Draft.Points[^1];
            if (double.IsFinite(end.X)
                && double.IsFinite(end.Y)
                && (end.X != last.X || end.Y != last.Y))
                section.Points.Add(end);
        }

        return GeometryLength.Feet(section, MeasureRate());
    }

    private GeometryPoint MeasureEnd(double x, double y)
    {
        if (SnapCrossing(x, y) is GeometryPoint crossing)
            return crossing;

        if (SnapEdge(x, y) is GeometryPoint meeting)
            return meeting;

        return GeometryGuideLock(x, y);
    }

    private double MeasureRate()
    {
        var pageId = LastPage.ShownPage();
        if (string.IsNullOrEmpty(pageId))
            pageId = MeasurePageId(_openPlace);

        if (string.IsNullOrEmpty(pageId))
            return 0;

        return FeetPerPaperInch(pageId);
    }

    private static string MeasurePageId(string? place)
    {
        if (string.IsNullOrEmpty(place))
            return "";

        var split = place.IndexOf('\n');
        if (split <= 0)
            return "";

        return place.Substring(0, split);
    }

    private bool MeasureInside(Point view)
    {
        return view.X >= 0
            && view.Y >= 0
            && view.X <= ActualWidth
            && view.Y <= ActualHeight;
    }

    private Thickness MeasureOffset(Point view, Size size)
    {
        var x = view.X + MeasureCardGap;
        var y = view.Y + MeasureCardGap;
        var width = ActualWidth;
        var height = ActualHeight;
        if (width > 0 && x + size.Width > width)
            x = view.X - MeasureCardGap - size.Width;

        if (height > 0 && y + size.Height > height)
            y = view.Y - MeasureCardGap - size.Height;

        if (x < 0)
            x = 0;

        if (y < 0)
            y = 0;

        return new Thickness(x, y, 0, 0);
    }
}
