using System.Data.Common;
using System.IO;
using System.Windows;
using System.Windows.Input;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private const double VertexDragSlop = 5;

    private const double VertexDragHit = 10;

    private bool _vertexDragHooked;

    static SheetView()
    {
        EventManager.RegisterClassHandler(
            typeof(SheetView),
            FrameworkElement.LoadedEvent,
            new RoutedEventHandler(OnSelectLoaded));
    }

    private static void OnSelectLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not SheetView view)
            return;

        view.ArmVertexDrag();
        view.ArmSectionMove();
        view.ArmPointEdit();
        view.ArmVertexContext();
        view.ArmEdgeContext();
        view.ArmDeleteKey();
    }

    private bool _vertexDragActive;

    private bool _vertexDragCaptured;

    private GeometryPoint _vertexDragStart;

    private GeometrySection? _vertexDragSection;

    private int _vertexDragIndex = -1;

    public bool GeometryVertexDrag(double startX, double startY, double endX, double endY)
    {
        if (ArmedToolId.Length > 0)
            return false;

        if (!Finite(startX, startY) || !Finite(endX, endY))
            return false;

        if (DragViewPixels(startX, startY, endX, endY) <= VertexDragSlop)
            return false;

        if (!HitSelectedVertex(startX, startY, out var section, out var index) || section is null)
            return false;

        var snapshot = CopyDragSection(section);
        var end = DragSnapPoint(section, index, endX, endY);
        if (!TryStretchBox(section, index, end.X, end.Y, section.Points))
        {
            if (TryStoredBox(snapshot, out _))
                return false;

            section.Points[index] = end;
        }

        if (!CommitDragSection(section, snapshot))
        {
            CopyDragOnto(section, snapshot);
            return false;
        }

        _pageStroke?.InvalidateVisual();
        if (Window.GetWindow(this) is MainWindow host)
            host.RefreshInstanceLists();
        return true;
    }

    private void ArmVertexDrag()
    {
        if (_vertexDragHooked)
            return;

        _vertexDragHooked = true;
        PreviewMouseLeftButtonDown += OnVertexDragDown;
        PreviewMouseLeftButtonUp += OnVertexDragUp;
        LostMouseCapture += OnVertexDragLost;
    }

    private void OnVertexDragDown(object sender, MouseButtonEventArgs e)
    {
        if (e.Handled || e.ChangedButton != MouseButton.Left)
            return;

        if (e.ClickCount > 1)
        {
            CancelVertexDrag();
            return;
        }

        if (ArmedToolId.Length > 0 || (Keyboard.Modifiers & ModifierKeys.Alt) == ModifierKeys.Alt)
            return;

        var view = e.GetPosition(this);
        if (_calibrating || OnLegendOverlay(view))
            return;

        var page = ViewToPage(view);
        if (!HitSelectedVertex(page.X, page.Y, out var section, out var index) || section is null)
            return;

        _vertexDragActive = true;
        _vertexDragSection = section;
        _vertexDragIndex = index;
        _vertexDragStart = page;
        _vertexDragCaptured = CaptureMouse();
    }

    private void OnVertexDragUp(object sender, MouseButtonEventArgs e)
    {
        if (!_vertexDragActive || e.ChangedButton != MouseButton.Left)
            return;

        var start = _vertexDragStart;
        var captured = _vertexDragCaptured;
        EndVertexDrag();
        var page = ViewToPage(e.GetPosition(this));
        if (captured && IsMouseCaptured)
            ReleaseMouseCapture();

        if (GeometryVertexDrag(start.X, start.Y, page.X, page.Y))
            e.Handled = true;
        else
            _pageStroke?.InvalidateVisual();
    }

    private void OnVertexDragLost(object sender, MouseEventArgs e)
    {
        if (!_vertexDragActive)
            return;

        EndVertexDrag();
        _pageStroke?.InvalidateVisual();
    }

    private void CancelVertexDrag()
    {
        var captured = _vertexDragCaptured;
        var active = _vertexDragActive;
        EndVertexDrag();
        if (captured && IsMouseCaptured)
            ReleaseMouseCapture();

        if (active)
            _pageStroke?.InvalidateVisual();
    }

    private void EndVertexDrag()
    {
        _vertexDragActive = false;
        _vertexDragCaptured = false;
        _vertexDragSection = null;
        _vertexDragIndex = -1;
    }

    private bool DraggingSectionPoint(GeometrySection section)
    {
        if (!_vertexDragActive || ArmedToolId.Length > 0 || !ReferenceEquals(section, _vertexDragSection))
            return false;

        if (_vertexDragIndex < 0 || _vertexDragIndex >= section.Points.Count)
            return false;

        var page = ViewToPage(Mouse.GetPosition(this));
        if (!Finite(page.X, page.Y))
            return false;

        return DragViewPixels(_vertexDragStart.X, _vertexDragStart.Y, page.X, page.Y) > VertexDragSlop;
    }

    private GeometryPoint DragPoint(GeometrySection section, int index)
    {
        if (!DraggingSectionPoint(section))
            return section.Points[index];

        var page = ViewToPage(Mouse.GetPosition(this));
        if (!Finite(page.X, page.Y))
            return section.Points[index];

        var snapped = DragSnapPoint(section, _vertexDragIndex, page.X, page.Y);
        var live = new List<GeometryPoint>();
        if (TryStretchBox(section, _vertexDragIndex, snapped.X, snapped.Y, live))
        {
            if (index >= 0 && index < live.Count)
                return live[index];

            return section.Points[index];
        }

        if (TryStoredBox(section, out _))
            return section.Points[index];

        if (index != _vertexDragIndex)
            return section.Points[index];

        return snapped;
    }

    private GeometryPoint DragSnapPoint(GeometrySection section, int index, double x, double y)
    {
        if (!VertexSnap)
            return new GeometryPoint(x, y);

        GeometryPoint? nearest = null;
        var nearestDistance = double.PositiveInfinity;
        foreach (var candidate in Sections)
        {
            for (var i = 0; i < candidate.Points.Count; i++)
            {
                if (ReferenceEquals(candidate, section) && DragSnapSkips(section, index, i))
                    continue;

                var point = candidate.Points[i];
                var distance = DragViewPixels(x, y, point.X, point.Y);
                if (distance > VertexSnapViewPixels || distance >= nearestDistance)
                    continue;

                nearestDistance = distance;
                nearest = point;
            }
        }

        if (nearest is GeometryPoint hit)
            return hit;

        return new GeometryPoint(x, y);
    }

    private static bool DragSnapSkips(GeometrySection section, int dragIndex, int index)
    {
        if (index == dragIndex)
            return true;

        if (!TryStoredBox(section, out _))
            return false;

        var dragged = dragIndex == 4 ? 0 : dragIndex;
        var other = index == 4 ? 0 : index;
        return dragged <= 3 && dragged == other;
    }

    private bool TryLiveBox(GeometrySection section, out Rect rect)
    {
        rect = default;
        if (!DraggingSectionPoint(section))
            return false;

        var page = ViewToPage(Mouse.GetPosition(this));
        if (!Finite(page.X, page.Y))
            return false;

        var snapped = DragSnapPoint(section, _vertexDragIndex, page.X, page.Y);
        var live = CopyDragSection(section);
        if (!TryStretchBox(live, _vertexDragIndex, snapped.X, snapped.Y, live.Points))
            return false;

        return TryStoredBox(live, out rect);
    }

    private static bool TryStretchBox(
        GeometrySection section,
        int dragIndex,
        double endX,
        double endY,
        List<GeometryPoint> points)
    {
        if (!TryStoredBox(section, out _))
            return false;

        if (dragIndex < 0 || dragIndex >= section.Points.Count || !Finite(endX, endY))
            return false;

        var corner = dragIndex == 4 ? 0 : dragIndex;
        if (corner > 3)
            return false;

        var first = section.Points[0];
        var opposite = section.Points[2];
        if (corner == 0)
            first = new GeometryPoint(endX, endY);
        else if (corner == 2)
            opposite = new GeometryPoint(endX, endY);
        else if (corner == 1)
        {
            first = new GeometryPoint(first.X, endY);
            opposite = new GeometryPoint(endX, opposite.Y);
        }
        else
        {
            first = new GeometryPoint(endX, first.Y);
            opposite = new GeometryPoint(opposite.X, endY);
        }

        if (first.X == opposite.X || first.Y == opposite.Y)
            return false;

        points.Clear();
        points.Add(first);
        points.Add(new GeometryPoint(opposite.X, first.Y));
        points.Add(opposite);
        points.Add(new GeometryPoint(first.X, opposite.Y));
        points.Add(first);
        return true;
    }

    private bool HitSelectedVertex(double x, double y, out GeometrySection? section, out int index)
    {
        if (!HitDragVertex(x, y, out section, out index) || section is null || !Selection.Contains(section))
        {
            section = null;
            index = -1;
            return false;
        }

        return true;
    }

    private bool HitDragVertex(double x, double y, out GeometrySection? section, out int index)
    {
        section = null;
        index = -1;
        if (!Finite(x, y))
            return false;

        var best = double.PositiveInfinity;
        GeometrySection? found = null;
        var foundIndex = -1;
        foreach (var candidate in Sections)
        {
            for (var i = 0; i < candidate.Points.Count; i++)
            {
                var distance = DragViewPixels(x, y, candidate.Points[i].X, candidate.Points[i].Y);
                if (distance >= best)
                    continue;

                best = distance;
                found = candidate;
                foundIndex = i;
            }
        }

        if (found is null || best > VertexDragHit)
            return false;

        section = found;
        index = foundIndex;
        return true;
    }

    private double DragViewPixels(double x0, double y0, double x1, double y1)
    {
        var dx = x1 - x0;
        var dy = y1 - y0;
        var distance = Math.Sqrt((dx * dx) + (dy * dy)) * DragViewScale();
        if (!double.IsFinite(distance))
            return double.PositiveInfinity;

        return distance;
    }

    private double DragViewScale()
    {
        ReadCalibrateView(out var scale, out _, out _);
        if (scale <= 0 || !double.IsFinite(scale))
            return 1;

        return scale;
    }

    private bool CommitDragSection(GeometrySection section, GeometrySection snapshot)
    {
        var store = JobGeometryStore();
        if (store is null)
            return false;

        var rate = FeetPerPaperInch(section.PageId);
        double? scale = rate == 0 ? null : rate;
        GeometryInstance? instance = null;
        try
        {
            instance = InstanceForDrag(store, snapshot);
            if (instance is null)
                return false;

            // Write the replacement before deleting the old row so the last section keeps its instance.
            store.WriteSection(instance, section, scale);
            store.DeleteSection(instance.Id, snapshot);
            return true;
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            if (instance is not null)
                DropDragRow(store, instance.Id, section);

            return false;
        }
    }

    private static void DropDragRow(GeometryStore store, string instanceId, GeometrySection section)
    {
        try
        {
            store.DeleteSection(instanceId, section);
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
        }
    }

    private static GeometryInstance? InstanceForDrag(GeometryStore store, GeometrySection section)
    {
        foreach (var instance in store.LoadJob())
        {
            foreach (var stored in instance.Sections)
            {
                if (SameStoredSection(stored, section))
                    return instance;
            }
        }

        return null;
    }

    private static GeometrySection CopyDragSection(GeometrySection section)
    {
        var copy = new GeometrySection
        {
            PageId = section.PageId,
            Length = section.Length
        };
        foreach (var point in section.Points)
            copy.Points.Add(point);
        foreach (var flag in section.EdgeFlags)
            copy.EdgeFlags.Add(flag);
        return copy;
    }

    private static void CopyDragOnto(GeometrySection target, GeometrySection source)
    {
        target.PageId = source.PageId;
        target.Length = source.Length;
        target.Points.Clear();
        foreach (var point in source.Points)
            target.Points.Add(point);
        target.EdgeFlags.Clear();
        foreach (var flag in source.EdgeFlags)
            target.EdgeFlags.Add(flag);
    }

    private static bool Finite(double x, double y)
    {
        return double.IsFinite(x) && double.IsFinite(y);
    }
}
