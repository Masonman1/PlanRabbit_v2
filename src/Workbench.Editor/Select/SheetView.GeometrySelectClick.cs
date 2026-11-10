using System.Windows;
using System.Windows.Input;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private static readonly int SelectClickHook = HookSelectClick();

    private const double SelectReach = 8;

    private int _nearestEdge = -1;

    private GeometryPoint _nearestEdgePoint;

    private bool _nearestEdgeArc;

    private GeometryPoint _nearestEdgeStart;

    private GeometryPoint _nearestEdgeThrough;

    private GeometryPoint _nearestEdgeEnd;

    private bool _selectClickHooked;

    private bool _selectClickOpen;

    private double _selectClickX;

    private double _selectClickY;

    public List<GeometrySection> Selection { get; } = new();

    private static int HookSelectClick()
    {
        EventManager.RegisterClassHandler(
            typeof(SheetView),
            FrameworkElement.LoadedEvent,
            new RoutedEventHandler(OnSelectClickLoaded));
        return 0;
    }

    private static void OnSelectClickLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not SheetView sheet || sheet._selectClickHooked)
            return;

        _ = SelectClickHook;
        sheet._selectClickHooked = true;
        sheet.PreviewMouseLeftButtonDown += sheet.OnSelectClick;
        sheet.PreviewMouseLeftButtonUp += sheet.OnSelectClickUp;
        sheet.LostMouseCapture += sheet.OnSelectClickLost;
    }

    private void OnSelectClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
            return;

        if (e.Handled || e.ClickCount != 1 || Keyboard.Modifiers != ModifierKeys.None)
        {
            _selectClickOpen = false;
            return;
        }

        var view = e.GetPosition(this);
        if (_calibrating || OnLegendOverlay(view))
        {
            _selectClickOpen = false;
            return;
        }

        var page = ViewToPage(view);
        if (ArmedToolId.Length > 0)
        {
            _selectClickOpen = false;
            GeometrySelectClick(page.X, page.Y);
            _pageStroke?.InvalidateVisual();
            return;
        }

        if (TryNearestSection(page.X, page.Y, out _))
        {
            _selectClickOpen = false;
            GeometrySelectClick(page.X, page.Y);
            _pageStroke?.InvalidateVisual();
            return;
        }

        // A miss waits for mouse-up so a drag can add without clearing first.
        _selectClickOpen = true;
        _selectClickX = page.X;
        _selectClickY = page.Y;
    }

    private void OnSelectClickUp(object sender, MouseButtonEventArgs e)
    {
        if (!_selectClickOpen || e.ChangedButton != MouseButton.Left)
            return;

        var x = _selectClickX;
        var y = _selectClickY;
        _selectClickOpen = false;
        var page = ViewToPage(e.GetPosition(this));
        if (DragViewPixels(x, y, page.X, page.Y) > VertexDragSlop)
            return;

        GeometrySelectClick(x, y);
        _pageStroke?.InvalidateVisual();
    }

    private void OnSelectClickLost(object sender, MouseEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
            _selectClickOpen = false;
    }

    public void GeometrySelectClick(double x, double y)
    {
        if (ArmedToolId.Length > 0)
            return;

        var modifiers = Keyboard.Modifiers;
        var control = (modifiers & ModifierKeys.Control) != 0;
        var shift = (modifiers & ModifierKeys.Shift) != 0;
        if (!TryNearestSection(x, y, out var nearest) || nearest is null)
        {
            GeometrySelectClear(control, shift);
            return;
        }

        if (control || shift)
            return;

        Selection.Clear();
        Selection.Add(nearest);
    }

    private bool TryNearestSection(double x, double y, out GeometrySection? nearest)
    {
        nearest = null;
        _nearestEdge = -1;
        _nearestEdgePoint = default;
        _nearestEdgeArc = false;
        _nearestEdgeStart = default;
        _nearestEdgeThrough = default;
        _nearestEdgeEnd = default;
        GeometrySection? found = null;
        var nearestDistance = double.PositiveInfinity;
        var scale = ViewScale();

        foreach (var section in Sections)
        {
            if (section.Points.Count < 2)
                continue;

            var points = section.Points;
            foreach (var step in GeometryLength.Walk(points, section.EdgeFlags, section.Closed))
            {
                if (step.Arc)
                {
                    var start = points[step.Edge];
                    var through = points[step.Edge + 1];
                    var end = points[step.Edge + 2];
                    if (GeometryLength.TrySweep(x, y, start, through, end, out var point, out var offset, out _, out var sweep))
                        Note(section, sweep * scale, step.Edge + offset, point, true, start, through, end);
                    else
                    {
                        NoteChord(section, step.Edge, start, through);
                        NoteChord(section, step.Edge + 1, through, end);
                    }

                    continue;
                }

                var chordEnd = step.Edge + 1 < points.Count ? points[step.Edge + 1] : points[0];
                NoteChord(section, step.Edge, points[step.Edge], chordEnd);
            }
        }

        if (found is null || nearestDistance > SelectReach)
        {
            nearest = null;
            _nearestEdge = -1;
            _nearestEdgePoint = default;
            _nearestEdgeArc = false;
            _nearestEdgeStart = default;
            _nearestEdgeThrough = default;
            _nearestEdgeEnd = default;
            return false;
        }

        nearest = found;
        return true;

        void NoteChord(GeometrySection section, int edge, GeometryPoint start, GeometryPoint end)
        {
            DistanceToEdge(x, y, start, end, out var point);
            Note(section, ViewPixels(x, y, point.X, point.Y), edge, point, false, start, start, end);
        }

        void Note(
            GeometrySection section,
            double distance,
            int edge,
            GeometryPoint point,
            bool arc,
            GeometryPoint start,
            GeometryPoint through,
            GeometryPoint end)
        {
            if (!double.IsFinite(distance) || distance >= nearestDistance)
                return;

            nearestDistance = distance;
            found = section;
            _nearestEdge = edge;
            _nearestEdgePoint = point;
            _nearestEdgeArc = arc;
            _nearestEdgeStart = start;
            _nearestEdgeThrough = through;
            _nearestEdgeEnd = end;
        }
    }

    private static double DistanceToEdge(
        double x,
        double y,
        GeometryPoint start,
        GeometryPoint end,
        out GeometryPoint point)
    {
        point = ClosestOnEdge(x, y, start, end.X - start.X, end.Y - start.Y);
        var ex = x - point.X;
        var ey = y - point.Y;
        return Math.Sqrt((ex * ex) + (ey * ey));
    }
}
