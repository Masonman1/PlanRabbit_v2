using System.Windows;
using System.Windows.Input;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private const double VertexDragSlop = 5;

    private const double VertexDragHit = 10;

    private bool _vertexDragCaptured;

    private GeometryPoint _vertexDragStart;

    private GeometrySection? _vertexDragSection;

    private bool _vertexDragHeld;

    private GeometryPoint _vertexDragPoint;

    private int _vertexDragCorner = -1;

    private GeometryPoint _vertexDragFirst;

    private GeometryPoint _vertexDragOpposite;

    private bool _liveDragReleased;

    private GeometryPoint _liveDragPoint;

    private List<GeometryPoint>? _liveDragCorners;

    public bool GeometryVertexDrag(double startX, double startY, double endX, double endY)
    {
        if (ArmedToolId.Length > 0)
            return false;

        if (!Finite(startX, startY) || !Finite(endX, endY))
            return false;

        if (ViewPixels(startX, startY, endX, endY) <= VertexDragSlop)
            return false;

        if (!HitSelectedVertex(startX, startY, out var section, out var point) || section is null)
            return false;

        var index = section.PointIndex(point);
        if (index < 0)
            return false;

        var snapshot = CopyDragSection(section);
        ReleaseDragVertex(section, point);
        var end = SnapWinner(endX, endY);
        var boxed = TryStoredBox(section, out _)
            && TryStretchBox(point.Ordinal, section.Points[0], section.Points[2], end.X, end.Y, section.Points);
        if (!boxed)
        {
            if (TryStoredBox(snapshot, out _))
                return false;

            section.Points[index] = end with { SectionId = point.SectionId, Ordinal = point.Ordinal };
        }

        if (!SectionCommit(snapshot, section))
        {
            CopyDragOnto(section, snapshot);
            return false;
        }

        InvalidateOverlay();
        if (Window.GetWindow(this) is MainWindow host)
            host.RefreshInstanceLists();
        return true;
    }

    private bool OnVertexDragDown(object sender, MouseButtonEventArgs e)
    {
        if (e.Handled || e.ChangedButton != MouseButton.Left)
            return false;

        if (e.ClickCount > 1)
        {
            CancelVertexDrag();
            return false;
        }

        if (ArmedToolId.Length > 0 || (Keyboard.Modifiers & ModifierKeys.Alt) == ModifierKeys.Alt)
            return false;

        var view = e.GetPosition(this);
        if (_calibrating || OnLegendOverlay(view))
            return false;

        var page = ToPage(view);
        if (!HitSelectedVertex(page.X, page.Y, out var section, out var point) || section is null)
            return false;

        _vertexDragSection = section;
        _vertexDragPoint = point;
        _vertexDragHeld = true;
        _vertexDragStart = page;
        _vertexDragCaptured = CaptureMouse();
        _vertexDragCorner = -1;
        _liveDragReleased = false;
        _liveDragCorners = null;
        if (TryStoredBox(section, out _) && point.Ordinal >= 0 && point.Ordinal <= 3)
        {
            _vertexDragCorner = point.Ordinal;
            _vertexDragFirst = section.Points[0];
            _vertexDragOpposite = section.Points[2];
        }

        return true;
    }

    private void OnVertexDragUp(object sender, MouseButtonEventArgs e)
    {
        if (!_vertexDragActive || e.ChangedButton != MouseButton.Left)
            return;

        var start = _vertexDragStart;
        var captured = _vertexDragCaptured;
        EndVertexDrag();
        var page = ToPage(e.GetPosition(this));
        if (captured && IsMouseCaptured)
            ReleaseMouseCapture();

        if (GeometryVertexDrag(start.X, start.Y, page.X, page.Y))
            e.Handled = true;
        else
            InvalidateOverlay();
    }

    private void OnVertexDragLost(object sender, MouseEventArgs e)
    {
        if (!_vertexDragActive)
            return;

        EndVertexDrag();
        InvalidateOverlay();
    }

    public void CancelVertexDrag()
    {
        var captured = _vertexDragCaptured;
        var active = _vertexDragActive;
        EndVertexDrag();
        if (captured && IsMouseCaptured)
            ReleaseMouseCapture();

        if (active)
            InvalidateOverlay();
    }

    private void EndVertexDrag()
    {
        _vertexDragCaptured = false;
        _vertexDragSection = null;
        _vertexDragHeld = false;
        _vertexDragPoint = default;
        _vertexDragCorner = -1;
        _liveDragReleased = false;
        _liveDragCorners = null;
        LeaveVertexDrag();
    }

    private void OnVertexDragMove(object sender, MouseEventArgs e)
    {
        if (!_vertexDragActive || _vertexDragSection is not GeometrySection section)
            return;

        if (!DraggingSectionPoint(section))
        {
            _liveDragCorners = null;
            _liveDragReleased = false;
            return;
        }

        var page = ToPage(e.GetPosition(this));
        if (!_liveDragReleased)
        {
            ReleaseDragVertex(section, _vertexDragPoint);
            _liveDragReleased = true;
        }

        var snapped = SnapWinner(page.X, page.Y);
        _liveDragPoint = snapped;
        _liveDragCorners = null;
        if (_vertexDragCorner >= 0)
        {
            var corners = new List<GeometryPoint>();
            if (TryStretchBox(_vertexDragCorner, _vertexDragFirst, _vertexDragOpposite, snapped.X, snapped.Y, corners))
                _liveDragCorners = corners;
        }
    }

    private bool DraggingSectionPoint(GeometrySection section)
    {
        if (!_vertexDragActive || ArmedToolId.Length > 0 || !ReferenceEquals(section, _vertexDragSection))
            return false;

        if (!_vertexDragHeld || section.PointIndex(_vertexDragPoint) < 0)
            return false;

        var page = ToPage(Mouse.GetPosition(this));
        if (!Finite(page.X, page.Y))
            return false;

        return ViewPixels(_vertexDragStart.X, _vertexDragStart.Y, page.X, page.Y) > VertexDragSlop;
    }

    private GeometryPoint DragPoint(GeometrySection section, int index)
    {
        if (!DraggingSectionPoint(section))
            return section.Points[index];

        var live = LiveDragPoint();
        if (_liveDragCorners is List<GeometryPoint> corners && index >= 0 && index < corners.Count)
            return corners[index];

        var stored = section.Points[index];
        if (!stored.SameKey(_vertexDragPoint))
            return stored;

        return live with { SectionId = stored.SectionId, Ordinal = stored.Ordinal };
    }

    private GeometryPoint LiveDragPoint()
    {
        HoldLiveDragPoint(_liveDragPoint);
        return _liveDragPoint;
    }

    private static bool TryStretchBox(
        int dragIndex,
        GeometryPoint storedFirst,
        GeometryPoint storedOpposite,
        double endX,
        double endY,
        List<GeometryPoint> points)
    {
        if (!Finite(endX, endY))
            return false;

        if (dragIndex < 0 || dragIndex > 3)
            return false;

        var first = storedFirst;
        var opposite = storedOpposite;
        if (dragIndex == 0)
            first = new GeometryPoint(first.SectionId, first.Ordinal, endX, endY);
        else if (dragIndex == 2)
            opposite = new GeometryPoint(opposite.SectionId, opposite.Ordinal, endX, endY);
        else if (dragIndex == 1)
        {
            first = new GeometryPoint(first.SectionId, first.Ordinal, first.X, endY);
            opposite = new GeometryPoint(opposite.SectionId, opposite.Ordinal, endX, opposite.Y);
        }
        else
        {
            first = new GeometryPoint(first.SectionId, first.Ordinal, endX, first.Y);
            opposite = new GeometryPoint(opposite.SectionId, opposite.Ordinal, opposite.X, endY);
        }

        var box = new GeometrySection();
        if (!WriteBox(box, first, opposite))
            return false;

        points.Clear();
        foreach (var point in box.Points)
            points.Add(point);
        return true;
    }

    private bool HitSelectedVertex(double x, double y, out GeometrySection? section, out GeometryPoint point)
    {
        if (!HitDragVertex(x, y, out section, out point) || section is null || !Selection.Contains(section))
        {
            section = null;
            point = default;
            return false;
        }

        return true;
    }

    private bool HitDragVertex(double x, double y, out GeometrySection? section, out GeometryPoint point)
    {
        section = null;
        point = default;
        if (!Finite(x, y))
            return false;

        var best = double.PositiveInfinity;
        GeometrySection? found = null;
        GeometryPoint foundPoint = default;
        foreach (var candidate in Sections)
        {
            foreach (var candidatePoint in candidate.Points)
            {
                var distance = ViewPixels(x, y, candidatePoint.X, candidatePoint.Y);
                if (distance >= best)
                    continue;

                best = distance;
                found = candidate;
                foundPoint = candidatePoint;
            }
        }

        if (found is null || best > VertexDragHit)
            return false;

        section = found;
        point = foundPoint;
        return true;
    }

    private static GeometrySection CopyDragSection(GeometrySection section)
    {
        var copy = new GeometrySection();
        SectionCopy.Copy(copy, section);
        return copy;
    }

    private static void CopyDragOnto(GeometrySection target, GeometrySection source)
    {
        SectionCopy.Copy(target, source);
    }

    private static bool Finite(double x, double y)
    {
        return double.IsFinite(x) && double.IsFinite(y);
    }
}
