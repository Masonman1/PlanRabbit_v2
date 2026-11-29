using System.Windows;

namespace Workbench.Editor;

public partial class SheetView
{
    private OverlayView? HitOverlay(Point page, OverlayView? only)
    {
        for (var i = _overlayViews.Count - 1; i >= 0; i--)
        {
            var item = _overlayViews[i];
            if (only is not null && !ReferenceEquals(item, only))
                continue;

            if (item.Image.Visibility != Visibility.Visible)
                continue;

            if (!double.IsFinite(item.Placement.Scale)
                || item.Placement.Scale == 0
                || !double.IsFinite(item.Placement.ScaleY)
                || item.Placement.ScaleY == 0
                || !double.IsFinite(item.Placement.Angle))
                continue;

            var source = item.Placement.ToSource(page);
            if (!double.IsFinite(source.X) || !double.IsFinite(source.Y))
                continue;

            if (source.X >= 0
                && source.Y >= 0
                && source.X <= item.PixelWidth
                && source.Y <= item.PixelHeight)
                return item;
        }

        return null;
    }
}
