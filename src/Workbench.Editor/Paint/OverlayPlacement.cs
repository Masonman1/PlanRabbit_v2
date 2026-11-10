using System.Windows;
using Workbench.Data;

namespace Workbench.Editor;

public readonly record struct OverlayPlacement(double AnchorX, double AnchorY, double SheetX, double SheetY, double Scale, double Angle)
{
    public double ScaleX => Scale;

    public double ScaleY { get; init; } = Scale;

    public static OverlayPlacement? FromRow(PageOverlayRow row)
    {
        if (row is null)
            return null;

        if (!row.Locked
            && row.OverlayX1 is null
            && row.OverlayY1 is null
            && row.SheetX1 is null
            && row.SheetY1 is null
            && row.OverlayX2 is null
            && row.OverlayY2 is null
            && row.SheetX2 is null
            && row.SheetY2 is null)
        {
            return new OverlayPlacement(0, 0, 0, 0, 1, PageOverlay.NormalizeAngle(row.Angle)) { ScaleY = 1 };
        }

        if (string.Equals(PageOverlay.NormalizeMode(row.Mode), PageOverlay.StretchMode, StringComparison.Ordinal))
            return StretchPlacement(row);

        if (row.OverlayX1 is not double overlayX1
            || row.OverlayY1 is not double overlayY1
            || row.SheetX1 is not double sheetX1
            || row.SheetY1 is not double sheetY1
            || row.OverlayX2 is not double overlayX2
            || row.OverlayY2 is not double overlayY2
            || row.SheetX2 is not double sheetX2
            || row.SheetY2 is not double sheetY2)
            return null;

        var source = Distance(overlayX1, overlayY1, overlayX2, overlayY2);
        var sheet = Distance(sheetX1, sheetY1, sheetX2, sheetY2);
        if (source <= 0 || sheet <= 0 || !double.IsFinite(source) || !double.IsFinite(sheet))
            return null;

        var scale = sheet / source;
        if (scale == 0 || !double.IsFinite(scale) || !double.IsFinite(row.Angle))
            return null;

        return new OverlayPlacement(overlayX1, overlayY1, sheetX1, sheetY1, scale, row.Angle);
    }

    public Point ToSource(Point host)
    {
        RequireFinite();
        var back = Rotate((host.X - SheetX) / Scale, (host.Y - SheetY) / ScaleY, -Angle);
        if (!double.IsFinite(back.X) || !double.IsFinite(back.Y))
            throw new InvalidOperationException("Overlay scale is not finite.");

        return new Point(AnchorX + back.X, AnchorY + back.Y);
    }

    public Point Map(Point source)
    {
        RequireFinite();
        var rotated = Rotate(source.X - AnchorX, source.Y - AnchorY, Angle);
        var mapped = new Point(SheetX + (Scale * rotated.X), SheetY + (ScaleY * rotated.Y));
        if (!double.IsFinite(mapped.X) || !double.IsFinite(mapped.Y))
            throw new InvalidOperationException("Overlay scale is not finite.");

        return mapped;
    }

    public OverlayPlacement WithGrab(Point grab, Point mouseHost)
    {
        RequireFinite();
        var rotated = Rotate(grab.X - AnchorX, grab.Y - AnchorY, Angle);
        var sheetX = mouseHost.X - (Scale * rotated.X);
        var sheetY = mouseHost.Y - (ScaleY * rotated.Y);
        if (!double.IsFinite(sheetX) || !double.IsFinite(sheetY))
            throw new InvalidOperationException("Overlay scale is not finite.");

        return new OverlayPlacement(AnchorX, AnchorY, sheetX, sheetY, Scale, Angle)
        {
            ScaleY = ScaleY
        };
    }

    public OverlayPlacement Rebase(Point grab, Point sheetPoint)
    {
        RequireFinite();
        if (!double.IsFinite(grab.X) || !double.IsFinite(grab.Y) || !double.IsFinite(sheetPoint.X) || !double.IsFinite(sheetPoint.Y))
            throw new InvalidOperationException("Overlay scale is not finite.");

        return new OverlayPlacement(grab.X, grab.Y, sheetPoint.X, sheetPoint.Y, Scale, Angle)
        {
            ScaleY = ScaleY
        };
    }

    public bool TryScale(Point secondSource, Point mouseHost, out OverlayPlacement scaled)
    {
        scaled = this;
        var source = Distance(AnchorX, AnchorY, secondSource.X, secondSource.Y);
        var sheet = Distance(SheetX, SheetY, mouseHost.X, mouseHost.Y);
        if (source <= 0 || sheet <= 0 || !double.IsFinite(source) || !double.IsFinite(sheet))
            return false;

        var scale = sheet / source;
        if (scale == 0 || !double.IsFinite(scale) || !double.IsFinite(Angle))
            return false;

        scaled = new OverlayPlacement(AnchorX, AnchorY, SheetX, SheetY, scale, Angle);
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
        var scale = sheet / source;
        if (!double.IsFinite(degrees) || scale == 0 || !double.IsFinite(scale))
            return false;

        aligned = new OverlayPlacement(AnchorX, AnchorY, SheetX, SheetY, scale, degrees);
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
        return Math.Sqrt((dx * dx) + (dy * dy));
    }

    private void RequireFinite()
    {
        if (!double.IsFinite(Scale) || !double.IsFinite(ScaleY) || !double.IsFinite(Angle))
            throw new InvalidOperationException("Overlay scale is not finite.");
    }

    private static OverlayPlacement? StretchPlacement(PageOverlayRow row)
    {
        if (row.OverlayX1 is not double overlayX1
            || row.OverlayY1 is not double overlayY1
            || row.SheetX1 is not double sheetX1
            || row.SheetY1 is not double sheetY1
            || row.OverlayX2 is not double overlayX2
            || row.OverlayY2 is not double overlayY2
            || row.SheetX2 is not double sheetX2
            || row.SheetY2 is not double sheetY2
            || !double.IsFinite(row.Angle))
            return null;

        var rotated = Rotate(overlayX2 - overlayX1, overlayY2 - overlayY1, row.Angle);
        if (rotated.X == 0 || rotated.Y == 0 || !double.IsFinite(rotated.X) || !double.IsFinite(rotated.Y))
            return null;

        var scaleX = (sheetX2 - sheetX1) / rotated.X;
        var scaleY = (sheetY2 - sheetY1) / rotated.Y;
        if (!double.IsFinite(scaleX) || !double.IsFinite(scaleY) || scaleX == 0 || scaleY == 0)
            return null;

        return new OverlayPlacement(overlayX1, overlayY1, sheetX1, sheetY1, scaleX, row.Angle)
        {
            ScaleY = scaleY
        };
    }
}
