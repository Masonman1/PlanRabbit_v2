using System.Windows;
using Workbench.Data;

namespace Workbench.Editor;

public readonly record struct OverlayPlacement(double AnchorX, double AnchorY, double SheetX, double SheetY, double Scale, double Angle)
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

    private static OverlayPlacement StretchPlacement(PageOverlayRow row)
    {
        var overlayX1 = row.OverlayX1 ?? 0;
        var overlayY1 = row.OverlayY1 ?? 0;
        var sheetX1 = row.SheetX1 ?? 0;
        var sheetY1 = row.SheetY1 ?? 0;
        var overlayX2 = row.OverlayX2 ?? 0;
        var overlayY2 = row.OverlayY2 ?? 0;
        var sheetX2 = row.SheetX2 ?? 0;
        var sheetY2 = row.SheetY2 ?? 0;
        var rotated = Rotate(overlayX2 - overlayX1, overlayY2 - overlayY1, row.Angle);
        if (rotated.X == 0 || rotated.Y == 0 || !double.IsFinite(rotated.X) || !double.IsFinite(rotated.Y))
            return Identity;

        var scaleX = (sheetX2 - sheetX1) / rotated.X;
        var scaleY = (sheetY2 - sheetY1) / rotated.Y;
        if (!double.IsFinite(scaleX) || !double.IsFinite(scaleY) || scaleX == 0 || scaleY == 0)
            return Identity;

        return new OverlayPlacement(overlayX1, overlayY1, sheetX1, sheetY1, scaleX, row.Angle)
        {
            ScaleY = scaleY
        };
    }
}
