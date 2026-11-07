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

    private const string ArcKind = "Arc";

    private bool _measureHooked;

    private bool _measureOver;

    private bool _measureBusy;

    private Border? _measureCard;

    private TextBlock? _measureText;

    private TranslateTransform? _measureShift;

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
            if (_measureCard is null || _measureText is null || _measureShift is null)
                return;

            if (!_measureOver || ArmedToolId != LinearToolId)
            {
                if (_measureCard.Visibility != Visibility.Collapsed)
                    _measureCard.Visibility = Visibility.Collapsed;

                return;
            }

            var text = MeasureCardText();
            var x = _measureView.X + MeasureCardGap;
            var y = _measureView.Y + MeasureCardGap;
            if (_measureCard.Visibility == Visibility.Visible
                && _measureText.Text == text
                && _measureShift.X == x
                && _measureShift.Y == y)
                return;

            _measureText.Text = text;
            _measureShift.X = x;
            _measureShift.Y = y;
            _measureCard.Visibility = Visibility.Visible;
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
        _measureShift = new TranslateTransform();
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
            RenderTransform = _measureShift,
            Child = _measureText
        };
        Panel.SetZIndex(_measureCard, 4);
        grid.Children.Add(_measureCard);
    }

    private string MeasureCardText()
    {
        var count = Draft.Points.Count.ToString(CultureInfo.InvariantCulture);
        var length = FormatFeetInches(MeasureFeet(_measureView));
        return MeasureTitle() + "\n" + count + "\n" + length;
    }

    private string MeasureTitle()
    {
        if (DraftKind == BoxKind)
            return BoxKind;

        if (MeasureArcOpen())
            return ArcKind;

        if (MeasureArcEnded())
            return FreehandKind;

        if (string.IsNullOrEmpty(DraftKind))
            return LinearToolId;

        return DraftKind;
    }

    private bool MeasureArcOpen()
    {
        return ReferenceEquals(_recordDraft, Draft) && _arcPhase != 0;
    }

    private bool MeasureArcEnded()
    {
        return ReferenceEquals(_recordDraft, Draft) && _arcPhase == 0 && _arcEnds.Count > 0;
    }

    private static string FormatFeetInches(double feet)
    {
        if (!double.IsFinite(feet) || feet <= 0)
            return "0'-0\"";

        var totalInches = Math.Round(feet * 12.0, MidpointRounding.AwayFromZero);
        if (!double.IsFinite(totalInches) || totalInches <= 0)
            return "0'-0\"";

        var inches = (long)totalInches;
        var wholeFeet = inches / 12;
        var remainder = inches % 12;
        return wholeFeet.ToString(CultureInfo.InvariantCulture)
            + "'-"
            + remainder.ToString(CultureInfo.InvariantCulture)
            + "\"";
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
        if (DraftKind == BoxKind)
            return BoxCorner(x, y);

        if (MeasureArcOpen())
            return ArcPoint(x, y);

        if (TrySnapVertex(x, y, out var vertex))
            return vertex;

        var ortho = Ortho(x, y);
        if (ortho.X != x || ortho.Y != y)
            return ortho;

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
}
