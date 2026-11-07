using System.Windows;
using System.Windows.Input;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private static readonly int SelectClickHook = HookSelectClick();

    private const double SelectReach = 8;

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
        var nearestDistance = double.PositiveInfinity;
        ReadCalibrateView(out var scale, out _, out _);
        if (scale <= 0 || !double.IsFinite(scale))
            scale = 1;

        foreach (var section in Sections)
        {
            if (section.Points.Count < 2)
                continue;

            var index = 1;
            while (index < section.Points.Count)
            {
                double distance;
                if (index + 1 < section.Points.Count && ArcEdgePair(section.EdgeFlags, index - 1))
                {
                    var start = section.Points[index - 1];
                    var through = section.Points[index];
                    var end = section.Points[index + 1];
                    if (GeometryLength.TrySweep(x, y, start, through, end, out _, out _, out _, out var sweep))
                        distance = sweep * scale;
                    else
                    {
                        var first = DistanceToEdge(x, y, start, through);
                        var second = DistanceToEdge(x, y, through, end);
                        distance = (first < second ? first : second) * scale;
                    }

                    index += 2;
                }
                else
                {
                    distance = DistanceToEdge(x, y, section.Points[index - 1], section.Points[index]) * scale;
                    index++;
                }

                if (!double.IsFinite(distance) || distance >= nearestDistance)
                    continue;

                nearestDistance = distance;
                nearest = section;
            }
        }

        if (nearest is null || nearestDistance > SelectReach)
        {
            nearest = null;
            return false;
        }

        return true;
    }

    private static double DistanceToEdge(double x, double y, GeometryPoint start, GeometryPoint end)
    {
        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        var lengthSquared = (dx * dx) + (dy * dy);
        if (lengthSquared == 0)
        {
            var px = x - start.X;
            var py = y - start.Y;
            return Math.Sqrt((px * px) + (py * py));
        }

        var t = ((x - start.X) * dx + (y - start.Y) * dy) / lengthSquared;
        if (t < 0)
            t = 0;
        else if (t > 1)
            t = 1;

        var cx = start.X + (t * dx);
        var cy = start.Y + (t * dy);
        var ex = x - cx;
        var ey = y - cy;
        return Math.Sqrt((ex * ex) + (ey * ey));
    }
}
