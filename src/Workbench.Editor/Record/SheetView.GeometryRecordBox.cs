using System.Windows.Input;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public void GeometryRecordBox(double x, double y)
    {
        if (ArmedToolId != LinearToolId || DraftKind != BoxKind)
            return;

        if (!double.IsFinite(x) || !double.IsFinite(y) || Draft.Points.Count >= 2)
            return;

        var corner = BoxCorner(x, y);
        if (Draft.Points.Count == 0)
        {
            Draft.Points.Add(corner);
            return;
        }

        var first = Draft.Points[0];
        if (corner.X == first.X || corner.Y == first.Y)
            return;

        Draft.Points.Add(corner);
        Draft.RubberBandEnd = null;
        FinishFreehandDraft();
    }

    private void AttachBoxInput()
    {
        PreviewMouseLeftButtonDown += OnBoxMouse;
    }

    private void OnBoxMouse(object sender, MouseButtonEventArgs e)
    {
        if (e.Handled || e.ChangedButton != MouseButton.Left || DraftKind != BoxKind)
            return;

        if (ArmedToolId != LinearToolId)
            return;

        var count = Draft.Points.Count;
        var page = ViewToPage(e.GetPosition(this));
        GeometryRecordBox(page.X, page.Y);
        if (count < 2)
            e.Handled = true;

        _pageStroke?.InvalidateVisual();
    }

    private GeometryPoint BoxCorner(double x, double y)
    {
        return SnapWinner(x, y);
    }

    private static bool WriteBox(GeometrySection section, GeometryPoint first, GeometryPoint opposite)
    {
        if (first.X == opposite.X || first.Y == opposite.Y)
            return false;

        section.Points.Clear();
        section.Points.Add(first);
        section.Points.Add(new GeometryPoint(opposite.X, first.Y));
        section.Points.Add(opposite);
        section.Points.Add(new GeometryPoint(first.X, opposite.Y));
        section.Points.Add(first);
        section.EdgeFlags.Clear();
        return true;
    }
}
