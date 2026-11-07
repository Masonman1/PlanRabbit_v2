using System.Windows.Input;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private const string LinearToolId = "Linear";

    private const double VertexSnapViewPixels = 8;

    public string ArmedToolId { get; set; } = "";

    public GeometryDraft Draft { get; private set; } = new();

    public void GeometryRecordClick(double x, double y)
    {
        if (ArmedToolId != LinearToolId)
            return;

        GeometryPoint point;
        if (TrySnapVertex(x, y, out var vertex))
            point = vertex;
        else
        {
            var ortho = Ortho(x, y);
            if (ortho.X != x || ortho.Y != y)
                point = ortho;
            else if (SnapCrossing(x, y) is GeometryPoint crossing)
                point = crossing;
            else if (SnapEdge(x, y) is GeometryPoint meeting)
                point = meeting;
            else
                point = GeometryGuideLock(x, y);
        }

        Draft.Points.Add(point);
    }

    private void AttachFreehandInput()
    {
        PreviewMouseLeftButtonDown += OnFreehandMouse;
    }

    private void OnFreehandMouse(object sender, MouseButtonEventArgs e)
    {
        if (e.Handled || e.ChangedButton != MouseButton.Left)
            return;

        if (_calibrating || OnLegendOverlay(e.GetPosition(this)))
            return;

        BindRecordDraft();
        if (_circleClosed || _arcPhase != 0 || ArmedToolId != LinearToolId || DraftKind == BoxKind)
            return;

        var page = ViewToPage(e.GetPosition(this));
        GeometryRecordClick(page.X, page.Y);
        e.Handled = true;
        _pageStroke?.InvalidateVisual();
    }

    private bool TrySnapVertex(double x, double y, out GeometryPoint vertex)
    {
        vertex = default;
        if (!VertexSnap)
            return false;

        ReadCalibrateView(out var scale, out _, out _);
        if (scale <= 0 || !double.IsFinite(scale))
            scale = 1;

        GeometryPoint? nearest = null;
        var nearestDistance = double.PositiveInfinity;
        foreach (var section in Sections)
        {
            foreach (var point in section.Points)
            {
                var dx = point.X - x;
                var dy = point.Y - y;
                var viewDistance = Math.Sqrt((dx * dx) + (dy * dy)) * scale;
                if (!double.IsFinite(viewDistance) || viewDistance > VertexSnapViewPixels || viewDistance >= nearestDistance)
                    continue;

                nearestDistance = viewDistance;
                nearest = point;
            }
        }

        if (nearest is not GeometryPoint hit)
            return false;

        vertex = hit;
        return true;
    }
}
