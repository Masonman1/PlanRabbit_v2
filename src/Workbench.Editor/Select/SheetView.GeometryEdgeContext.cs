using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private bool _edgeContextHooked;

    public bool GeometryEdgeArc(double x, double y)
    {
        if (ArmedToolId.Length > 0)
            return false;

        if (!HitContextEdge(x, y, out var section, out var edgePoint, out var point) || section is null)
            return false;

        var edge = section.PointIndex(edgePoint);
        if (edge < 0)
            return false;

        var through = ArcThrough(section.Points[edge], section.Points[edge + 1], point);
        var snapshot = CopyEdgeSection(section);
        InsertArcPoint(section, edge, through);
        if (!SectionCommit(snapshot, section))
        {
            CopyEdgeOnto(section, snapshot);
            return false;
        }

        InvalidateOverlay();
        if (Window.GetWindow(this) is MainWindow host)
            host.RefreshInstanceLists();
        return true;
    }

    private void ArmEdgeContext()
    {
        if (_edgeContextHooked)
            return;

        _edgeContextHooked = true;
        PreviewMouseRightButtonUp += OnEdgeContextUp;
    }

    private void OnEdgeContextUp(object sender, MouseButtonEventArgs e)
    {
        if (e.Handled || e.ChangedButton != MouseButton.Right)
            return;

        if (ArmedToolId.Length > 0)
            return;

        var view = e.GetPosition(this);
        if (OnLegendOverlay(view))
            return;

        var page = ToPage(view);
        if (!HitContextEdge(page.X, page.Y, out _, out _, out _))
            return;

        var add = new MenuItem { Header = "Add point" };
        add.Click += (_, _) => GeometryPointInsert(page.X, page.Y);
        var arc = new MenuItem { Header = "Add arc point" };
        arc.Click += (_, _) => GeometryEdgeArc(page.X, page.Y);
        OpenContextMenu(e, add, arc);
    }

    private bool HitContextEdge(double x, double y, out GeometrySection? section, out GeometryPoint edgePoint, out GeometryPoint point)
    {
        return EdgeHit(x, y, out section, out edgePoint, out point);
    }

    private bool HitEdgeVertex(double x, double y)
    {
        return HitDragVertex(x, y, out _, out _);
    }

    private static void InsertArcPoint(GeometrySection section, int edge, GeometryPoint point)
    {
        FlagSplit(section, edge, point, true);
    }

    private static GeometryPoint ArcThrough(GeometryPoint start, GeometryPoint end, GeometryPoint onChord)
    {
        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        var length = Math.Sqrt((dx * dx) + (dy * dy));
        if (length == 0 || !double.IsFinite(length))
            return onChord;

        // Page Y grows downward, so clockwise of the chord is (-dy, dx).
        // A hit on the open chord is set off that side by a quarter of the chord.
        var quarter = length / 4;
        return new GeometryPoint(0, 0, 
            onChord.X + ((-dy / length) * quarter),
            onChord.Y + ((dx / length) * quarter));
    }

    private static GeometrySection CopyEdgeSection(GeometrySection section)
    {
        var copy = new GeometrySection();
        SectionCopy.Copy(copy, section);
        return copy;
    }

    private static void CopyEdgeOnto(GeometrySection target, GeometrySection source)
    {
        SectionCopy.Copy(target, source);
    }

}
