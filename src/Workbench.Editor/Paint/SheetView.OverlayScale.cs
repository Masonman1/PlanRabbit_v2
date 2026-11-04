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
            hit.Placement = _overlayRevert.WithGrab(_overlayGrab, page);
            ApplyOverlayView();
            ShowOverlayCard(view);
            return;
        }

        if (_overlayTarget is null)
            return;

        if (_overlayStep == 1)
        {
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
            PageOverlay.UniformMode);
    }

    private void TrackOverlay(Point view)
    {
        if (_overlayStep == 0 && !_overlayModeChosen)
            _overlayMode = OverlayModeUnder(view);

        if (_overlayTarget is null || !TryOverlayPage(view, out var page))
            return;

        if (_overlayStep == 1)
        {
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
            PageOverlay.MoveMode);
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

        var scale = locked.Scale <= 0 || !double.IsFinite(locked.Scale) ? 1 : locked.Scale;
        var dx = locked.SheetX - _overlayRevert.SheetX - (scale * (locked.AnchorX - _overlayRevert.AnchorX));
        var dy = locked.SheetY - _overlayRevert.SheetY - (scale * (locked.AnchorY - _overlayRevert.AnchorY));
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

    private void LockOverlayPoints(
        double overlayX1,
        double overlayY1,
        double sheetX1,
        double sheetY1,
        double overlayX2,
        double overlayY2,
        double sheetX2,
        double sheetY2,
        string mode)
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
                mode);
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
            _overlayUniformText.Margin = new Thickness(0, 0, 0, 4);
            var modes = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                IsHitTestVisible = true
            };
            modes.Children.Add(_overlayMoveText);
            modes.Children.Add(_overlayUniformText);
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
        if (_overlayMoveText is null || _overlayUniformText is null)
            return;

        var move = string.Equals(_overlayMode, PageOverlay.MoveMode, StringComparison.Ordinal);
        _overlayMoveText.FontWeight = move ? FontWeights.Bold : FontWeights.Normal;
        _overlayUniformText.FontWeight = move ? FontWeights.Normal : FontWeights.Bold;
        _overlayMoveText.TextDecorations = move ? TextDecorations.Underline : null;
        _overlayUniformText.TextDecorations = move ? null : TextDecorations.Underline;
    }

    private string OverlayCardText()
    {
        if (string.Equals(_overlayMode, PageOverlay.MoveMode, StringComparison.Ordinal))
        {
            return _overlayStep == 0
                ? "Click a point on the overlay"
                : "Click again to lock";
        }

        return _overlayStep switch
        {
            0 => "Click a point on the overlay",
            1 => "Click the sheet where that point belongs",
            2 => "Click a second point on the overlay",
            _ => "Click where that second point belongs"
        };
    }

    private readonly record struct OverlayPlacement(double AnchorX, double AnchorY, double SheetX, double SheetY, double Scale)
    {
        public static OverlayPlacement Identity => new(0, 0, 0, 0, 1);

        public static OverlayPlacement FromRow(PageOverlayRow row)
        {
            if (!row.Locked)
                return Identity;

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

            return new OverlayPlacement(overlayX1, overlayY1, sheetX1, sheetY1, sheet / source);
        }

        public Point ToSource(Point host)
        {
            var scale = Scale <= 0 || !double.IsFinite(Scale) ? 1 : Scale;
            return new Point(
                AnchorX + ((host.X - SheetX) / scale),
                AnchorY + ((host.Y - SheetY) / scale));
        }

        public OverlayPlacement WithGrab(Point grab, Point mouseHost)
        {
            var scale = Scale <= 0 || !double.IsFinite(Scale) ? 1 : Scale;
            return new OverlayPlacement(
                AnchorX,
                AnchorY,
                mouseHost.X - (scale * (grab.X - AnchorX)),
                mouseHost.Y - (scale * (grab.Y - AnchorY)),
                scale);
        }

        public OverlayPlacement Rebase(Point grab, Point sheetPoint)
        {
            var scale = Scale <= 0 || !double.IsFinite(Scale) ? 1 : Scale;
            return new OverlayPlacement(grab.X, grab.Y, sheetPoint.X, sheetPoint.Y, scale);
        }

        public bool TryScale(Point secondSource, Point mouseHost, out OverlayPlacement scaled)
        {
            scaled = this;
            var source = Distance(AnchorX, AnchorY, secondSource.X, secondSource.Y);
            var sheet = Distance(SheetX, SheetY, mouseHost.X, mouseHost.Y);
            if (source <= 0 || sheet <= 0 || !double.IsFinite(source) || !double.IsFinite(sheet))
                return false;

            scaled = new OverlayPlacement(AnchorX, AnchorY, SheetX, SheetY, sheet / source);
            return true;
        }

        public static double Distance(double x1, double y1, double x2, double y2)
        {
            var dx = x2 - x1;
            var dy = y2 - y1;
            var distance = Math.Sqrt((dx * dx) + (dy * dy));
            return double.IsFinite(distance) ? distance : 0;
        }
    }
}
