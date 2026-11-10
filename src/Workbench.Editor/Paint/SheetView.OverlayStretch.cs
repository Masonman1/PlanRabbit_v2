using System.Windows;
using Workbench.Data;

namespace Workbench.Editor;

public partial class SheetView
{
    private Point _overlayStretchA;

    private Point _overlayStretchB;

    private Point _overlayStretchSheetA;

    private void AcceptOverlayStretch(Point view)
    {
        if (!TryOverlayPage(view, out var page))
            return;

        if (_overlayStep == 0)
        {
            var hit = HitOverlay(page, null);
            if (hit is null)
                return;

            _overlayTarget = hit;
            _overlayRevert = hit.Placement;
            _overlayStretchA = hit.Placement.ToSource(page);
            _overlayStep = 1;
            ShowOverlayCard(view);
            return;
        }

        var target = _overlayTarget;
        if (target is null)
            return;

        if (_overlayStep == 1)
        {
            if (HitOverlay(page, target) is null)
                return;

            var second = target.Placement.ToSource(page);
            var span = OverlayPlacement.Distance(_overlayStretchA.X, _overlayStretchA.Y, second.X, second.Y);
            if (span <= 0 || !double.IsFinite(span))
                return;

            _overlayStretchB = second;
            _overlayStep = 2;
            ShowOverlayCard(view);
            return;
        }

        if (_overlayStep == 2)
        {
            _overlayStretchSheetA = page;
            _overlayStep = 3;
            ShowOverlayCard(view);
            return;
        }

        if (_overlayStep == 3)
        {
            if (!TryStretchAngle(page, out var angle))
            {
                target.Placement = _overlayRevert;
                ApplyOverlayView();
                return;
            }

            var turned = TurnOverlay(_overlayRevert, angle);
            target.Placement = turned;
            _overlayLocked = turned;
            _overlayStep = 4;
            ApplyOverlayView();
            ShowOverlayCard(view);
            return;
        }

        if (_overlayStep == 4)
        {
            if (HitOverlay(page, target) is null)
                return;

            _overlayGrab = _overlayLocked.ToSource(page);
            target.Placement = _overlayLocked.WithGrab(_overlayGrab, page);
            _overlayStep = 5;
            ApplyOverlayView();
            ShowOverlayCard(view);
            return;
        }

        if (_overlayStep == 5)
        {
            var locked = _overlayLocked.Rebase(_overlayGrab, page);
            target.Placement = locked;
            _overlayLocked = locked;
            _overlayStep = 6;
            ApplyOverlayView();
            ShowOverlayCard(view);
            return;
        }

        if (_overlayStep == 6)
        {
            if (HitOverlay(page, target) is null)
                return;

            var second = target.Placement.ToSource(page);
            var pin = new Point(_overlayLocked.AnchorX, _overlayLocked.AnchorY);
            if (SharesStretchAxis(pin, second, _overlayLocked.Angle))
                return;

            _overlaySecond = second;
            _overlayStep = 7;
            ShowOverlayCard(view);
            return;
        }

        if (!TryStretchScales(_overlayLocked, _overlaySecond, page, out var scaled))
            return;

        target.Placement = scaled;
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
            PageOverlay.StretchMode,
            scaled.Angle);
    }

    private void TrackOverlayStretch(Point view)
    {
        var target = _overlayTarget;
        if (target is null || !TryOverlayPage(view, out var page))
            return;

        if (_overlayStep == 3)
        {
            target.Placement = TryStretchAngle(page, out var angle)
                ? TurnOverlay(_overlayRevert, angle)
                : _overlayRevert;
            ApplyOverlayView();
            return;
        }

        if (_overlayStep == 5)
        {
            target.Placement = _overlayLocked.WithGrab(_overlayGrab, page);
            ApplyOverlayView();
            return;
        }

        if (_overlayStep == 7 && TryStretchScales(_overlayLocked, _overlaySecond, page, out var scaled))
        {
            target.Placement = scaled;
            ApplyOverlayView();
        }
    }

    private bool TryStretchAngle(Point sheetEnd, out double angle)
    {
        angle = double.NaN;
        var sourceX = _overlayStretchB.X - _overlayStretchA.X;
        var sourceY = _overlayStretchB.Y - _overlayStretchA.Y;
        var sheetX = sheetEnd.X - _overlayStretchSheetA.X;
        var sheetY = sheetEnd.Y - _overlayStretchSheetA.Y;
        var source = OverlayPlacement.Distance(0, 0, sourceX, sourceY);
        var sheet = OverlayPlacement.Distance(0, 0, sheetX, sheetY);
        if (source <= 0 || sheet <= 0 || !double.IsFinite(source) || !double.IsFinite(sheet))
            return false;

        var scaleX = _overlayRevert.Scale;
        var scaleY = _overlayRevert.ScaleY;
        if (!double.IsFinite(scaleX) || scaleX == 0 || !double.IsFinite(scaleY) || scaleY == 0)
            return false;
        var phi = Math.Atan2(sheetY, sheetX);
        var cos = Math.Cos(phi);
        var sin = Math.Sin(phi);
        var denom = ((cos * cos) / (scaleX * scaleX)) + ((sin * sin) / (scaleY * scaleY));
        if (!(denom > 0) || !double.IsFinite(denom))
            return false;

        var k = source / Math.Sqrt(denom);
        if (!(k > 0) || !double.IsFinite(k))
            return false;

        var alongX = k * cos / scaleX;
        var alongY = k * sin / scaleY;
        var degrees = (Math.Atan2(alongY, alongX) - Math.Atan2(sourceY, sourceX)) * 180.0 / Math.PI;
        if (!double.IsFinite(degrees))
            return false;

        angle = PageOverlay.NormalizeAngle(degrees);
        return true;
    }

    private static bool SharesStretchAxis(Point pin, Point second, double angle)
    {
        if (second.X == pin.X || second.Y == pin.Y)
            return true;

        var rotated = OverlayPlacement.Rotate(second.X - pin.X, second.Y - pin.Y, angle);
        return !double.IsFinite(rotated.X)
            || !double.IsFinite(rotated.Y)
            || rotated.X == 0
            || rotated.Y == 0;
    }

    private static bool TryStretchScales(OverlayPlacement basis, Point second, Point mouse, out OverlayPlacement scaled)
    {
        scaled = basis;
        var rotated = OverlayPlacement.Rotate(second.X - basis.AnchorX, second.Y - basis.AnchorY, basis.Angle);
        if (rotated.X == 0 || rotated.Y == 0 || !double.IsFinite(rotated.X) || !double.IsFinite(rotated.Y))
            return false;

        var scaleX = (mouse.X - basis.SheetX) / rotated.X;
        var scaleY = (mouse.Y - basis.SheetY) / rotated.Y;
        if (!double.IsFinite(scaleX) || !double.IsFinite(scaleY) || scaleX == 0 || scaleY == 0)
            return false;

        scaled = new OverlayPlacement(basis.AnchorX, basis.AnchorY, basis.SheetX, basis.SheetY, scaleX, basis.Angle)
        {
            ScaleY = scaleY
        };
        return true;
    }

    private static OverlayPlacement TurnOverlay(OverlayPlacement placement, double angle)
    {
        return new OverlayPlacement(
            placement.AnchorX,
            placement.AnchorY,
            placement.SheetX,
            placement.SheetY,
            placement.Scale,
            angle)
        {
            ScaleY = placement.ScaleY
        };
    }
}
