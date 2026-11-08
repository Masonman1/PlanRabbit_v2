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

        Draft.Points.Add(SnapWinner(x, y));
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
                NoteSnapVertex(x, y, scale, point, ref nearest, ref nearestDistance);
        }

        NoteOpenDraftVertices(x, y, scale, ref nearest, ref nearestDistance);

        if (nearest is not GeometryPoint hit)
            return false;

        vertex = hit;
        return true;
    }

    private void NoteOpenDraftVertices(
        double x,
        double y,
        double scale,
        ref GeometryPoint? nearest,
        ref double nearestDistance)
    {
        if (ArmedToolId != LinearToolId)
            return;

        var points = Draft.Points;
        for (var i = 0; i < points.Count; i++)
        {
            if (DraftGuideThrough(i))
                continue;

            NoteSnapVertex(x, y, scale, points[i], ref nearest, ref nearestDistance);
        }
    }

    private static void NoteSnapVertex(
        double x,
        double y,
        double scale,
        GeometryPoint point,
        ref GeometryPoint? nearest,
        ref double nearestDistance)
    {
        var dx = point.X - x;
        var dy = point.Y - y;
        var viewDistance = Math.Sqrt((dx * dx) + (dy * dy)) * scale;
        if (!double.IsFinite(viewDistance) || viewDistance > VertexSnapViewPixels || viewDistance >= nearestDistance)
            return;

        nearestDistance = viewDistance;
        nearest = point;
    }
}
