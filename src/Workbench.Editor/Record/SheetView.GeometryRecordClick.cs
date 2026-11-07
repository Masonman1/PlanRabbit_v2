using System.Windows.Input;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private const string LinearToolId = "Linear";

    public string ArmedToolId { get; set; } = "";

    public GeometryDraft Draft { get; private set; } = new();

    public void GeometryRecordClick(double x, double y)
    {
        if (ArmedToolId != LinearToolId)
            return;

        if (TrySnapVertex(x, y, out var vertex))
        {
            Draft.Points.Add(vertex);
            return;
        }

        if (SnapCrossing(x, y) is GeometryPoint crossing)
        {
            Draft.Points.Add(crossing);
            return;
        }

        if (SnapEdge(x, y) is GeometryPoint meeting)
        {
            Draft.Points.Add(meeting);
            return;
        }

        Draft.Points.Add(GeometryGuideLock(x, y));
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

        var snapped = Snap(x, y);
        foreach (var section in Sections)
        {
            foreach (var point in section.Points)
            {
                if (point != snapped)
                    continue;

                var dx = point.X - x;
                var dy = point.Y - y;
                if (Math.Sqrt((dx * dx) + (dy * dy)) <= 10)
                {
                    vertex = snapped;
                    return true;
                }
            }
        }

        return false;
    }
}
