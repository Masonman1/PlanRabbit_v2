using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Workbench.Data;

namespace Workbench.Editor;

public partial class SheetView
{
    private const double OverlayCardGap = 16;

    private static readonly int OverlayScaleHook = HookOverlayScale();

    private bool _overlayScaling;

    private int _overlayStep;

    private string? _overlaySession;

    private OverlayView? _overlayTarget;

    private OverlayPlacement _overlayRevert;

    private OverlayPlacement _overlayLocked;

    private Point _overlayGrab;

    private Point _overlaySecond;

    private Border? _overlayCard;

    private TextBlock? _overlayText;

    private TextBlock? _overlayMoveText;

    private TextBlock? _overlayUniformText;

    private TextBlock? _overlayAlignText;

    private TextBlock? _overlayStretchText;

    private string _overlayMode = PageOverlay.MoveMode;

    private bool _overlayModeChosen;

    private string _overlayCardMark = "";

    private Window? _overlayWindow;

    public bool OverlayScaling => _overlayScaling;

    public void BeginOverlayScale()
    {
        if (OverlayHostPageId().Length == 0)
            return;

        if (_overlayScaling)
            CancelOverlayScale();

        _overlaySession = Session;
        Session = "overlay";
        _overlayScaling = true;
        _overlayStep = 0;
        _overlayTarget = null;
        _overlayMode = OverlayStartMode();
        _overlayModeChosen = false;
        HookOverlayKeys();
        ShowOverlayCard(new Point(OverlayCardGap, OverlayCardGap));
    }

    public void CancelOverlayScale()
    {
        if (!_overlayScaling)
            return;

        if (_overlayTarget is not null)
            _overlayTarget.Placement = _overlayRevert;

        EndOverlayScale();
        ApplyOverlayView();
    }

    private static int HookOverlayScale()
    {
        EventManager.RegisterClassHandler(
            typeof(SheetView),
            UIElement.PreviewMouseLeftButtonDownEvent,
            new MouseButtonEventHandler(OnOverlayDown));
        EventManager.RegisterClassHandler(
            typeof(SheetView),
            UIElement.PreviewMouseMoveEvent,
            new MouseEventHandler(OnOverlayMove));
        return 0;
    }

    private static void OnOverlayDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not SheetView sheet || !sheet._overlayScaling || e.Handled || e.ChangedButton != MouseButton.Left)
            return;

        sheet.AcceptOverlayPoint(e.GetPosition(sheet));
        e.Handled = true;
    }

    private static void OnOverlayMove(object sender, MouseEventArgs e)
    {
        if (sender is not SheetView sheet || !sheet._overlayScaling)
            return;

        var view = e.GetPosition(sheet);
        sheet.TrackOverlay(view);
        sheet.ShowOverlayCard(view);
    }

    private void AcceptOverlayPoint(Point view)
    {
        if (TryChooseOverlayMode(view))
        {
            ShowOverlayCard(view);
            return;
        }

        if (OverlayStretchArmed(view))
        {
            AcceptOverlayStretch(view);
            return;
        }

        if (!TryOverlayPage(view, out var page))
            return;

        if (_overlayStep == 0)
        {
            var hit = HitOverlay(page, null);
            if (hit is null)
                return;

            if (!_overlayModeChosen)
                _overlayMode = PageOverlay.NormalizeMode(hit.Row.Mode);

            _overlayTarget = hit;
            _overlayRevert = hit.Placement;
            _overlayGrab = hit.Placement.ToSource(page);
            _overlayStep = 1;
            if (string.Equals(_overlayMode, PageOverlay.AlignMode, StringComparison.Ordinal))
            {
                var pinned = _overlayRevert.Rebase(_overlayGrab, page);
                _overlaySecond = SecondOverlayPoint(hit, _overlayGrab);
                _overlayLocked = pinned;
                hit.Placement = pinned;
            }
            else
            {
                hit.Placement = _overlayRevert.WithGrab(_overlayGrab, page);
            }

            ApplyOverlayView();
            ShowOverlayCard(view);
            return;
        }

        if (_overlayTarget is null)
            return;

        if (_overlayStep == 1)
        {
            if (string.Equals(_overlayMode, PageOverlay.AlignMode, StringComparison.Ordinal))
            {
                if (_overlayLocked.TryAlign(_overlaySecond, page, out var aligned))
                    _overlayTarget.Placement = aligned;
                else
                    _overlayTarget.Placement = _overlayLocked;

                ApplyOverlayView();
                LockOverlayAlign(_overlayTarget.Placement);
                return;
            }

            var locked = _overlayRevert.Rebase(_overlayGrab, page);
            _overlayTarget.Placement = locked;
            ApplyOverlayView();
            if (string.Equals(_overlayMode, PageOverlay.MoveMode, StringComparison.Ordinal))
            {
                LockOverlayMove(locked);
                return;
            }

            _overlayLocked = locked;
            _overlayStep = 2;
            ShowOverlayCard(view);
            return;
        }

        if (_overlayStep == 2)
        {
            if (HitOverlay(page, _overlayTarget) is null)
                return;

            var second = _overlayTarget.Placement.ToSource(page);
            if (OverlayPlacement.Distance(_overlayLocked.AnchorX, _overlayLocked.AnchorY, second.X, second.Y) <= 0)
                return;

            _overlaySecond = second;
            _overlayStep = 3;
            ShowOverlayCard(view);
            return;
        }

        if (_overlayStep != 3)
            return;

        if (!_overlayLocked.TryScale(_overlaySecond, page, out var scaled))
            return;

        _overlayTarget.Placement = scaled;
        ApplyOverlayView();
        LockOverlayPoints(
            _overlayLocked.AnchorX,
            _overlayLocked.AnchorY,
            _overlayLocked.SheetX,
            _overlayLocked.SheetY,
            _overlaySecond.X,
            _overlaySecond.Y,
            page.X,
            page.Y,
            PageOverlay.UniformMode,
            scaled.Angle);
    }

    private void TrackOverlay(Point view)
    {
        if (_overlayStep == 0 && !_overlayModeChosen)
            _overlayMode = OverlayModeUnder(view);

        if (string.Equals(_overlayMode, PageOverlay.StretchMode, StringComparison.Ordinal))
        {
            TrackOverlayStretch(view);
            return;
        }

        if (_overlayTarget is null || !TryOverlayPage(view, out var page))
            return;

        if (_overlayStep == 1)
        {
            if (string.Equals(_overlayMode, PageOverlay.AlignMode, StringComparison.Ordinal))
            {
                if (_overlayLocked.TryAlign(_overlaySecond, page, out var aligned))
                    _overlayTarget.Placement = aligned;
                else
                    _overlayTarget.Placement = _overlayLocked;

                ApplyOverlayView();
                return;
            }

            _overlayTarget.Placement = _overlayRevert.WithGrab(_overlayGrab, page);
            ApplyOverlayView();
            return;
        }

        if (_overlayStep == 3 && _overlayLocked.TryScale(_overlaySecond, page, out var scaled))
        {
            _overlayTarget.Placement = scaled;
            ApplyOverlayView();
        }
    }

    private bool TryOverlayPage(Point view, out Point page)
    {
        var point = ViewToPage(view);
        page = new Point(point.X, point.Y);
        return double.IsFinite(page.X) && double.IsFinite(page.Y);
    }

    private void EndOverlayScale()
    {
        _overlayScaling = false;
        _overlayStep = 0;
        _overlayTarget = null;
        if (_overlayCard is not null)
            _overlayCard.Visibility = Visibility.Collapsed;

        Dispatcher.BeginInvoke(new Action(RestoreOverlaySession), DispatcherPriority.Background);
    }

    private void RestoreOverlaySession()
    {
        if (_overlayScaling || Session != "overlay")
            return;

        Session = _overlaySession;
    }

    private void HookOverlayKeys()
    {
        var window = Window.GetWindow(this);
        if (window is null || ReferenceEquals(window, _overlayWindow))
            return;

        if (_overlayWindow is not null)
            _overlayWindow.PreviewKeyDown -= OnOverlaySheetKey;

        _overlayWindow = window;
        _overlayWindow.PreviewKeyDown += OnOverlaySheetKey;
    }

    private void OnOverlaySheetKey(object sender, KeyEventArgs e)
    {
        if (e.Handled || e.Key != Key.Escape || !_overlayScaling)
            return;

        CancelOverlayScale();
        e.Handled = true;
    }

    private string OverlayStartMode()
    {
        string? mode = null;
        foreach (var item in _overlayViews)
        {
            var stored = PageOverlay.NormalizeMode(item.Row.Mode);
            if (mode is null)
                mode = stored;
            else if (!string.Equals(mode, stored, StringComparison.Ordinal))
                return PageOverlay.MoveMode;
        }

        return mode ?? PageOverlay.MoveMode;
    }

    private string OverlayModeUnder(Point view)
    {
        if (!TryOverlayPage(view, out var page))
            return OverlayStartMode();

        var hit = HitOverlay(page, null);
        if (hit is null)
            return OverlayStartMode();

        return PageOverlay.NormalizeMode(hit.Row.Mode);
    }

    private bool TryChooseOverlayMode(Point view)
    {
        var hit = InputHitTest(view) as DependencyObject;
        while (hit is not null)
        {
            if (ReferenceEquals(hit, _overlayMoveText))
            {
                ChooseOverlayMode(PageOverlay.MoveMode);
                return true;
            }

            if (ReferenceEquals(hit, _overlayUniformText))
            {
                ChooseOverlayMode(PageOverlay.UniformMode);
                return true;
            }

            if (ReferenceEquals(hit, _overlayAlignText))
            {
                ChooseOverlayMode(PageOverlay.AlignMode);
                return true;
            }

            if (ReferenceEquals(hit, _overlayStretchText))
            {
                ChooseOverlayMode(PageOverlay.StretchMode);
                return true;
            }

            hit = hit is Visual visual ? VisualTreeHelper.GetParent(visual) : null;
        }

        return false;
    }

    private void ChooseOverlayMode(string mode)
    {
        var same = string.Equals(_overlayMode, mode, StringComparison.Ordinal);
        _overlayModeChosen = true;
        if (same)
            return;

        if (_overlayTarget is not null)
        {
            _overlayTarget.Placement = _overlayRevert;
            ApplyOverlayView();
        }

        _overlayMode = mode;
        _overlayStep = 0;
        _overlayTarget = null;
    }

    private void LockOverlayMove(OverlayPlacement locked)
    {
        if (!TryShiftedOverlay(locked, out var overlayX1, out var overlayY1, out var sheetX1, out var sheetY1, out var overlayX2, out var overlayY2, out var sheetX2, out var sheetY2))
        {
            var scale = locked.Scale <= 0 || !double.IsFinite(locked.Scale) ? 1 : locked.Scale;
            overlayX1 = locked.AnchorX;
            overlayY1 = locked.AnchorY;
            sheetX1 = locked.SheetX;
            sheetY1 = locked.SheetY;
            overlayX2 = locked.AnchorX + 1;
            overlayY2 = locked.AnchorY;
            sheetX2 = locked.SheetX + scale;
            sheetY2 = locked.SheetY;
        }

        LockOverlayPoints(
            overlayX1,
            overlayY1,
            sheetX1,
            sheetY1,
            overlayX2,
            overlayY2,
            sheetX2,
            sheetY2,
            PageOverlay.MoveMode,
            locked.Angle);
    }

    private bool TryShiftedOverlay(
        OverlayPlacement locked,
        out double overlayX1,
        out double overlayY1,
        out double sheetX1,
        out double sheetY1,
        out double overlayX2,
        out double overlayY2,
        out double sheetX2,
        out double sheetY2)
    {
        overlayX1 = 0;
        overlayY1 = 0;
        sheetX1 = 0;
        sheetY1 = 0;
        overlayX2 = 0;
        overlayY2 = 0;
        sheetX2 = 0;
        sheetY2 = 0;
        if (_overlayTarget is null)
            return false;

        var row = _overlayTarget.Row;
        if (row.OverlayX1 is not double ox1
            || row.OverlayY1 is not double oy1
            || row.SheetX1 is not double sx1
            || row.SheetY1 is not double sy1
            || row.OverlayX2 is not double ox2
            || row.OverlayY2 is not double oy2
            || row.SheetX2 is not double sx2
            || row.SheetY2 is not double sy2)
            return false;

        if (OverlayPlacement.Distance(ox1, oy1, ox2, oy2) <= 0
            || OverlayPlacement.Distance(sx1, sy1, sx2, sy2) <= 0)
            return false;

        var scaleX = OverlayPlacement.AxisScale(locked.Scale);
        var scaleY = OverlayPlacement.AxisScale(locked.ScaleY);
        var rotated = OverlayPlacement.Rotate(
            locked.AnchorX - _overlayRevert.AnchorX,
            locked.AnchorY - _overlayRevert.AnchorY,
            locked.Angle);
        var dx = locked.SheetX - _overlayRevert.SheetX - (scaleX * rotated.X);
        var dy = locked.SheetY - _overlayRevert.SheetY - (scaleY * rotated.Y);
        if (!double.IsFinite(dx) || !double.IsFinite(dy))
            return false;

        overlayX1 = ox1;
        overlayY1 = oy1;
        sheetX1 = sx1 + dx;
        sheetY1 = sy1 + dy;
        overlayX2 = ox2;
        overlayY2 = oy2;
        sheetX2 = sx2 + dx;
        sheetY2 = sy2 + dy;
        return true;
    }

    private void LockOverlayAlign(OverlayPlacement placed)
    {
        var second = _overlaySecond;
        var sheet = placed.Map(second);
        if (OverlayPlacement.Distance(placed.AnchorX, placed.AnchorY, second.X, second.Y) <= 0
            || OverlayPlacement.Distance(placed.SheetX, placed.SheetY, sheet.X, sheet.Y) <= 0)
        {
            var scale = placed.Scale <= 0 || !double.IsFinite(placed.Scale) ? 1 : placed.Scale;
            var step = OverlayPlacement.Rotate(1, 0, placed.Angle);
            second = new Point(placed.AnchorX + 1, placed.AnchorY);
            sheet = new Point(placed.SheetX + (scale * step.X), placed.SheetY + (scale * step.Y));
        }

        LockOverlayPoints(
            placed.AnchorX,
            placed.AnchorY,
            placed.SheetX,
            placed.SheetY,
            second.X,
            second.Y,
            sheet.X,
            sheet.Y,
            PageOverlay.AlignMode,
            placed.Angle);
    }

    private static Point SecondOverlayPoint(OverlayView hit, Point grab)
    {
        var row = hit.Row;
        if (DistinctOverlayPoint(grab, row.OverlayX2, row.OverlayY2, out var second))
            return second;

        if (DistinctOverlayPoint(grab, row.OverlayX1, row.OverlayY1, out second))
            return second;

        var center = new Point(hit.PixelWidth / 2.0, hit.PixelHeight / 2.0);
        if (OverlayPlacement.Distance(grab.X, grab.Y, center.X, center.Y) > 0)
            return center;

        var best = new Point(grab.X + 1, grab.Y);
        var bestDistance = 0.0;
        var corners = new[]
        {
            new Point(0, 0),
            new Point(hit.PixelWidth, 0),
            new Point(0, hit.PixelHeight),
            new Point(hit.PixelWidth, hit.PixelHeight)
        };
        foreach (var corner in corners)
        {
            var distance = OverlayPlacement.Distance(grab.X, grab.Y, corner.X, corner.Y);
            if (distance <= bestDistance)
                continue;

            bestDistance = distance;
            best = corner;
        }

        return best;
    }

    private static bool DistinctOverlayPoint(Point grab, double? x, double? y, out Point point)
    {
        point = default;
        if (x is not double px || y is not double py)
            return false;

        if (OverlayPlacement.Distance(grab.X, grab.Y, px, py) <= 0)
            return false;

        point = new Point(px, py);
        return true;
    }

    private void LockOverlayPoints(
        double overlayX1,
        double overlayY1,
        double sheetX1,
        double sheetY1,
        double overlayX2,
        double overlayY2,
        double sheetX2,
        double sheetY2,
        string mode,
        double angle)
    {
        if (_overlayTarget is null)
            return;

        try
        {
            new PageOverlay().Lock(
                _overlayTarget.Row.Id,
                overlayX1,
                overlayY1,
                sheetX1,
                sheetY1,
                overlayX2,
                overlayY2,
                sheetX2,
                sheetY2,
                mode,
                angle);
        }
        catch (Exception error)
        {
            MessageBox.Show(Window.GetWindow(this), error.Message, "Overlay", MessageBoxButton.OK, MessageBoxImage.Warning);
            CancelOverlayScale();
            return;
        }

        var host = OverlayHostPageId();
        EndOverlayScale();
        var main = HostWindow();
        if (main is not null)
            main.ShowStoredOverlays(host);
        else
            ReloadOverlays();
    }

    private void ShowOverlayCard(Point view)
    {
        if (Content is not Grid grid)
            return;

        if (_overlayCard is null)
        {
            _overlayMoveText = OverlayModeLabel();
            _overlayMoveText.Text = PageOverlay.MoveMode;
            _overlayMoveText.Margin = new Thickness(0, 0, 12, 4);
            _overlayUniformText = OverlayModeLabel();
            _overlayUniformText.Text = PageOverlay.UniformMode;
            _overlayUniformText.Margin = new Thickness(0, 0, 12, 4);
            _overlayAlignText = OverlayModeLabel();
            _overlayAlignText.Text = PageOverlay.AlignMode;
            _overlayAlignText.Margin = new Thickness(0, 0, 12, 4);
            _overlayStretchText = OverlayModeLabel();
            _overlayStretchText.Text = PageOverlay.StretchMode;
            _overlayStretchText.Margin = new Thickness(0, 0, 0, 4);
            var modes = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                IsHitTestVisible = true
            };
            modes.Children.Add(_overlayMoveText);
            modes.Children.Add(_overlayUniformText);
            modes.Children.Add(_overlayAlignText);
            modes.Children.Add(_overlayStretchText);
            _overlayText = new TextBlock
            {
                Foreground = Brushes.Black,
                VerticalAlignment = VerticalAlignment.Top,
                IsHitTestVisible = false
            };
            var stack = new StackPanel { IsHitTestVisible = true };
            stack.Children.Add(modes);
            stack.Children.Add(_overlayText);
            _overlayCard = new Border
            {
                Background = Brushes.White,
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(4),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                IsHitTestVisible = true,
                Visibility = Visibility.Collapsed,
                Child = stack
            };
            Panel.SetZIndex(_overlayCard, 5);
            grid.Children.Add(_overlayCard);
        }

        if (_overlayText is null)
            return;

        var text = OverlayCardText();
        var mark = _overlayMode + "\n" + text;
        var size = _overlayCard.DesiredSize;
        if (_overlayCardMark != mark || size.Width <= 0 || size.Height <= 0)
        {
            ShowOverlayMode();
            _overlayText.Text = text;
            _overlayCard.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            size = _overlayCard.DesiredSize;
            _overlayCardMark = mark;
        }

        _overlayText.Text = text;
        _overlayCard.Visibility = Visibility.Visible;
        _overlayCard.Margin = OverlayCardOffset(view, size);
    }

    private Thickness OverlayCardOffset(Point view, Size size)
    {
        var x = view.X + OverlayCardGap;
        var y = view.Y + OverlayCardGap;
        var width = ActualWidth;
        var height = ActualHeight;
        if (width > 0 && x + size.Width > width)
            x = view.X - OverlayCardGap - size.Width;

        if (height > 0 && y + size.Height > height)
            y = view.Y - OverlayCardGap - size.Height;

        if (x < 0)
            x = 0;

        if (y < 0)
            y = 0;

        return new Thickness(x, y, 0, 0);
    }

    private static TextBlock OverlayModeLabel()
    {
        return new TextBlock
        {
            Foreground = Brushes.Black,
            Background = Brushes.Transparent,
            Padding = new Thickness(2, 1, 2, 1),
            IsHitTestVisible = true,
            VerticalAlignment = VerticalAlignment.Top
        };
    }

    private void ShowOverlayMode()
    {
        ShowOverlayChoice(_overlayMoveText, PageOverlay.MoveMode);
        ShowOverlayChoice(_overlayUniformText, PageOverlay.UniformMode);
        ShowOverlayChoice(_overlayAlignText, PageOverlay.AlignMode);
        ShowOverlayChoice(_overlayStretchText, PageOverlay.StretchMode);
    }

    private void ShowOverlayChoice(TextBlock? label, string mode)
    {
        if (label is null)
            return;

        var chosen = string.Equals(_overlayMode, mode, StringComparison.Ordinal);
        label.FontWeight = chosen ? FontWeights.Bold : FontWeights.Normal;
        label.TextDecorations = chosen ? TextDecorations.Underline : null;
    }

    private string OverlayCardText()
    {
        if (string.Equals(_overlayMode, PageOverlay.StretchMode, StringComparison.Ordinal))
            return OverlayStretchCardText();

        if (string.Equals(_overlayMode, PageOverlay.MoveMode, StringComparison.Ordinal))
        {
            return _overlayStep == 0
                ? "Click a point on the overlay"
                : "Click again to lock";
        }

        if (string.Equals(_overlayMode, PageOverlay.AlignMode, StringComparison.Ordinal))
        {
            return _overlayStep == 0
                ? "Click a point on the overlay"
                : "Click where the second point belongs";
        }

        return _overlayStep switch
        {
            0 => "Click a point on the overlay",
            1 => "Click the sheet where that point belongs",
            2 => "Click a second point on the overlay",
            _ => "Click where that second point belongs"
        };
    }

    private readonly record struct OverlayPlacement(double AnchorX, double AnchorY, double SheetX, double SheetY, double Scale, double Angle)
    {
        public double ScaleX => Scale;

        public double ScaleY { get; init; } = Scale;

        public static OverlayPlacement Identity => new(0, 0, 0, 0, 1, 0);

        public static OverlayPlacement FromRow(PageOverlayRow row)
        {
            if (!row.Locked)
                return Identity;

            if (string.Equals(PageOverlay.NormalizeMode(row.Mode), PageOverlay.StretchMode, StringComparison.Ordinal))
                return StretchPlacement(row);

            var overlayX1 = row.OverlayX1 ?? 0;
            var overlayY1 = row.OverlayY1 ?? 0;
            var sheetX1 = row.SheetX1 ?? 0;
            var sheetY1 = row.SheetY1 ?? 0;
            var overlayX2 = row.OverlayX2 ?? 0;
            var overlayY2 = row.OverlayY2 ?? 0;
            var sheetX2 = row.SheetX2 ?? 0;
            var sheetY2 = row.SheetY2 ?? 0;
            var source = Distance(overlayX1, overlayY1, overlayX2, overlayY2);
            var sheet = Distance(sheetX1, sheetY1, sheetX2, sheetY2);
            if (source <= 0 || sheet <= 0 || !double.IsFinite(source) || !double.IsFinite(sheet))
                return Identity;

            return new OverlayPlacement(overlayX1, overlayY1, sheetX1, sheetY1, sheet / source, row.Angle);
        }

        public Point ToSource(Point host)
        {
            var scaleX = AxisScale(Scale);
            var scaleY = AxisScale(ScaleY);
            var back = Rotate((host.X - SheetX) / scaleX, (host.Y - SheetY) / scaleY, -Angle);
            return new Point(AnchorX + back.X, AnchorY + back.Y);
        }

        public Point Map(Point source)
        {
            var scaleX = AxisScale(Scale);
            var scaleY = AxisScale(ScaleY);
            var rotated = Rotate(source.X - AnchorX, source.Y - AnchorY, Angle);
            return new Point(SheetX + (scaleX * rotated.X), SheetY + (scaleY * rotated.Y));
        }

        public OverlayPlacement WithGrab(Point grab, Point mouseHost)
        {
            var scaleX = AxisScale(Scale);
            var scaleY = AxisScale(ScaleY);
            var rotated = Rotate(grab.X - AnchorX, grab.Y - AnchorY, Angle);
            return new OverlayPlacement(
                AnchorX,
                AnchorY,
                mouseHost.X - (scaleX * rotated.X),
                mouseHost.Y - (scaleY * rotated.Y),
                scaleX,
                Angle)
            {
                ScaleY = scaleY
            };
        }

        public OverlayPlacement Rebase(Point grab, Point sheetPoint)
        {
            var scaleX = AxisScale(Scale);
            var scaleY = AxisScale(ScaleY);
            return new OverlayPlacement(grab.X, grab.Y, sheetPoint.X, sheetPoint.Y, scaleX, Angle)
            {
                ScaleY = scaleY
            };
        }

        public bool TryScale(Point secondSource, Point mouseHost, out OverlayPlacement scaled)
        {
            scaled = this;
            var source = Distance(AnchorX, AnchorY, secondSource.X, secondSource.Y);
            var sheet = Distance(SheetX, SheetY, mouseHost.X, mouseHost.Y);
            if (source <= 0 || sheet <= 0 || !double.IsFinite(source) || !double.IsFinite(sheet))
                return false;

            scaled = new OverlayPlacement(AnchorX, AnchorY, SheetX, SheetY, sheet / source, Angle);
            return true;
        }

        public bool TryAlign(Point secondSource, Point mouseHost, out OverlayPlacement aligned)
        {
            aligned = this;
            var sourceX = secondSource.X - AnchorX;
            var sourceY = secondSource.Y - AnchorY;
            var sheetX = mouseHost.X - SheetX;
            var sheetY = mouseHost.Y - SheetY;
            var source = Distance(0, 0, sourceX, sourceY);
            var sheet = Distance(0, 0, sheetX, sheetY);
            if (source <= 0 || sheet <= 0 || !double.IsFinite(source) || !double.IsFinite(sheet))
                return false;

            var degrees = (Math.Atan2(sheetY, sheetX) - Math.Atan2(sourceY, sourceX)) * 180.0 / Math.PI;
            if (!double.IsFinite(degrees))
                return false;

            aligned = new OverlayPlacement(AnchorX, AnchorY, SheetX, SheetY, sheet / source, degrees);
            return true;
        }

        public static Point Rotate(double x, double y, double degrees)
        {
            var radians = degrees * Math.PI / 180.0;
            var cos = Math.Cos(radians);
            var sin = Math.Sin(radians);
            return new Point((x * cos) - (y * sin), (x * sin) + (y * cos));
        }

        public static double Distance(double x1, double y1, double x2, double y2)
        {
            var dx = x2 - x1;
            var dy = y2 - y1;
            var distance = Math.Sqrt((dx * dx) + (dy * dy));
            return double.IsFinite(distance) ? distance : 0;
        }

        public static double AxisScale(double scale)
        {
            return double.IsFinite(scale) && scale != 0 ? scale : 1;
        }
    }
}
