using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Workbench.Data;

namespace Workbench.Editor;

public partial class SheetView
{
    private static readonly int OverlayScaleHook = HookOverlayScale();

    private bool _overlayScaling;

    private int _overlayStep;

    private string? _overlaySession;

    private OverlayView? _overlayTarget;

    private OverlayPlacement _overlayRevert;

    private OverlayPlacement _overlayLocked;

    private Point _overlayGrab;

    private Point _overlaySecond;

    private string _overlayMode = PageOverlay.MoveMode;

    private string _overlayScaleId = "";

    private readonly List<OverlayView> _overlayHeld = new();

    private Window? _overlayWindow;

    public bool OverlayScaling => _overlayScaling;

    public void BeginOverlayScale(string mode, string overlayId)
    {
        if (OverlayHostPageId().Length == 0 || string.IsNullOrEmpty(overlayId))
            return;

        if (_overlayTarget is not null)
        {
            _overlayTarget.Placement = _overlayRevert;
            ApplyOverlayView();
        }

        if (!_overlayScaling)
        {
            _overlaySession = Session;
            Session = "overlay";
            _overlayScaling = true;
        }

        _overlayMode = PageOverlay.NormalizeMode(mode);
        _overlayStep = 0;
        _overlayTarget = null;
        _overlayScaleId = overlayId;
        HoldOtherOverlays(overlayId);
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
            new MouseEventHandler(OnOverlayMove),
            true);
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
        sheet.ApplyHeldOverlayView();
    }

    private void AcceptOverlayPoint(Point view)
    {
        EnsureScaleTarget();
        if (string.Equals(_overlayMode, PageOverlay.StretchMode, StringComparison.Ordinal))
        {
            AcceptOverlayStretch(view);
            return;
        }

        if (!TryOverlayPage(view, out var page))
            return;

        if (_overlayStep == 0)
        {
            var hit = HitOverlay(page, null);
            if (hit is null || !string.Equals(hit.Row.Id, _overlayScaleId, StringComparison.Ordinal))
                return;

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
            var span = OverlayPlacement.Distance(_overlayLocked.AnchorX, _overlayLocked.AnchorY, second.X, second.Y);
            if (span <= 0 || !double.IsFinite(span))
                return;

            _overlaySecond = second;
            _overlayStep = 3;
            ShowOverlayCard(view);
            return;
        }

        if (_overlayStep != 3)
            return;

        if (string.Equals(_overlayMode, PageOverlay.AlignMode, StringComparison.Ordinal))
        {
            if (!_overlayLocked.TryAlign(_overlaySecond, page, out var aligned))
                return;

            _overlayTarget.Placement = aligned;
            ApplyOverlayView();
            LockOverlayAlign(aligned);
            return;
        }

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
        if (string.Equals(_overlayMode, PageOverlay.StretchMode, StringComparison.Ordinal))
        {
            TrackOverlayStretch(view);
            return;
        }

        if (_overlayTarget is null || !TryOverlayPage(view, out var page))
            return;

        if (_overlayStep == 1)
        {
            _overlayTarget.Placement = _overlayRevert.WithGrab(_overlayGrab, page);
            ApplyOverlayView();
            return;
        }

        if (_overlayStep != 3)
            return;

        if (string.Equals(_overlayMode, PageOverlay.AlignMode, StringComparison.Ordinal))
        {
            if (!_overlayLocked.TryAlign(_overlaySecond, page, out var aligned))
                return;

            _overlayTarget.Placement = aligned;
            ApplyOverlayView();
            return;
        }

        if (_overlayLocked.TryScale(_overlaySecond, page, out var scaled))
        {
            _overlayTarget.Placement = scaled;
            ApplyOverlayView();
        }
    }

    private bool TryOverlayPage(Point view, out Point page)
    {
        var point = ToPage(view);
        page = new Point(point.X, point.Y);
        return double.IsFinite(page.X) && double.IsFinite(page.Y);
    }

    private void EndOverlayScale()
    {
        _overlayScaling = false;
        _overlayStep = 0;
        _overlayTarget = null;
        _overlayScaleId = "";
        RestoreHeldOverlays();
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

    private void LockOverlayMove(OverlayPlacement locked)
    {
        if (!TryShiftedOverlay(locked, out var overlayX1, out var overlayY1, out var sheetX1, out var sheetY1, out var overlayX2, out var overlayY2, out var sheetX2, out var sheetY2))
        {
            CancelOverlayScale();
            return;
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
        if (row.OverlayX1 is null
            && row.OverlayY1 is null
            && row.SheetX1 is null
            && row.SheetY1 is null
            && row.OverlayX2 is null
            && row.OverlayY2 is null
            && row.SheetX2 is null
            && row.SheetY2 is null)
        {
            var source1 = new Point(0, 0);
            var source2 = new Point(_overlayTarget.PixelWidth, 0);
            var sheet1 = locked.Map(source1);
            var sheet2 = locked.Map(source2);
            overlayX1 = source1.X;
            overlayY1 = source1.Y;
            sheetX1 = sheet1.X;
            sheetY1 = sheet1.Y;
            overlayX2 = source2.X;
            overlayY2 = source2.Y;
            sheetX2 = sheet2.X;
            sheetY2 = sheet2.Y;
            return true;
        }

        if (row.OverlayX1 is not double ox1
            || row.OverlayY1 is not double oy1
            || row.SheetX1 is not double sx1
            || row.SheetY1 is not double sy1
            || row.OverlayX2 is not double ox2
            || row.OverlayY2 is not double oy2
            || row.SheetX2 is not double sx2
            || row.SheetY2 is not double sy2)
            return false;

        var source = OverlayPlacement.Distance(ox1, oy1, ox2, oy2);
        var sheet = OverlayPlacement.Distance(sx1, sy1, sx2, sy2);
        if (source <= 0 || sheet <= 0 || !double.IsFinite(source) || !double.IsFinite(sheet))
            return false;

        var scaleX = locked.Scale;
        var scaleY = locked.ScaleY;
        if (!double.IsFinite(scaleX) || !double.IsFinite(scaleY))
            return false;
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

        string? missing;
        while (true)
        {
            try
            {
                missing = new PageOverlay().LockFor(
                    _folder,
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
                break;
            }
            catch (Exception error) when ((error is IOException
                or UnauthorizedAccessException
                or System.Data.Common.DbException) && ExternalFault.Is(error))
            {
                if (ExternalFault.Show(Window.GetWindow(this), error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                CancelOverlayScale();
                return;
            }
            catch (Exception error) when (error is IOException
                or UnauthorizedAccessException
                or System.Data.Common.DbException)
            {
                MessageBox.Show(Window.GetWindow(this), error.Message, "Overlay", MessageBoxButton.OK, MessageBoxImage.Warning);
                CancelOverlayScale();
                return;
            }
        }

        if (missing is not null)
        {
            MessageBox.Show(Window.GetWindow(this), missing, "Overlay", MessageBoxButton.OK, MessageBoxImage.Warning);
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

    private void EnsureScaleTarget()
    {
        if (_overlayScaleId.Length == 0)
            return;

        foreach (var item in _overlayViews)
        {
            if (string.Equals(item.Row.Id, _overlayScaleId, StringComparison.Ordinal))
                continue;

            HoldOtherOverlays(_overlayScaleId);
            return;
        }
    }

    private void HoldOtherOverlays(string overlayId)
    {
        RestoreHeldOverlays();
        for (var i = _overlayViews.Count - 1; i >= 0; i--)
        {
            var item = _overlayViews[i];
            if (string.Equals(item.Row.Id, overlayId, StringComparison.Ordinal))
                continue;

            _overlayViews.RemoveAt(i);
            _overlayHeld.Add(item);
        }
    }

    private void RestoreHeldOverlays()
    {
        foreach (var item in _overlayHeld)
            _overlayViews.Add(item);

        _overlayHeld.Clear();
    }

    private void ApplyHeldOverlayView()
    {
        if (_overlayHeld.Count == 0)
            return;

        foreach (var item in _overlayHeld)
            _overlayViews.Add(item);

        ApplyOverlayView();
        foreach (var item in _overlayHeld)
            _overlayViews.Remove(item);
    }
}
