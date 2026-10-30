using System.Windows.Input;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private const double LastPointViewPixels = 5;

    public bool GeometryFinishLastPoint(double x, double y)
    {
        BindRecordDraft();
        if (_circleClosed || ArmedToolId != LinearToolId || DraftKind == BoxKind || Draft.Points.Count < 1)
            return false;

        if (_arcPhase != 0 || DraftPointEndsArc(Draft.Points.Count - 1))
            return false;

        if (!double.IsFinite(x) || !double.IsFinite(y))
            return false;

        var last = Draft.Points[^1];
        Draft.Points.Add(PlaceWithinViewPixels(last, new GeometryPoint(x, y), LastPointViewPixels));
        return true;
    }

    private void AttachLastPointInput()
    {
        PreviewMouseLeftButtonDown += OnLastPointMouse;
    }

    private void OnLastPointMouse(object sender, MouseButtonEventArgs e)
    {
        if (e.Handled || e.ChangedButton != MouseButton.Left || e.ClickCount < 2)
            return;

        var page = ViewToPage(e.GetPosition(this));
        if (!GeometryFinishLastPoint(page.X, page.Y))
            return;

        e.Handled = true;
    }

    private GeometryPoint PlaceWithinViewPixels(GeometryPoint last, GeometryPoint click, double viewPixels)
    {
        ReadCalibrateView(out var scale, out _, out _);
        if (scale <= 0 || !double.IsFinite(scale))
            scale = 1;

        var pageDx = click.X - last.X;
        var pageDy = click.Y - last.Y;
        var viewDistance = Math.Sqrt((pageDx * pageDx) + (pageDy * pageDy)) * scale;
        if (!double.IsFinite(viewDistance) || viewDistance <= viewPixels)
            return click;

        var factor = viewPixels / viewDistance;
        return new GeometryPoint(last.X + (pageDx * factor), last.Y + (pageDy * factor));
    }
}
