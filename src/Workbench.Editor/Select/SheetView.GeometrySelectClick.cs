using System.Windows;
using System.Windows.Input;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private static readonly int SelectClickHook = HookSelectClick();

    private const double SelectReach = 8;

    private bool _selectClickHooked;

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
    }

    private void OnSelectClick(object sender, MouseButtonEventArgs e)
    {
        if (e.Handled || e.ChangedButton != MouseButton.Left || e.ClickCount != 1)
            return;

        if (Keyboard.Modifiers != ModifierKeys.None)
            return;

        var view = e.GetPosition(this);
        if (_calibrating || OnLegendOverlay(view))
            return;

        var page = ViewToPage(view);
        GeometrySelectClick(page.X, page.Y);
        _pageStroke?.InvalidateVisual();
    }

    public void GeometrySelectClick(double x, double y)
    {
        if (ArmedToolId.Length > 0)
            return;

        GeometrySection? nearest = null;
        var nearestDistance = double.PositiveInfinity;
        ReadCalibrateView(out var scale, out _, out _);
        if (scale <= 0 || !double.IsFinite(scale))
            scale = 1;

        foreach (var section in Sections)
        {
            if (section.Points.Count < 2)
                continue;

            for (var i = 1; i < section.Points.Count; i++)
            {
                var distance = DistanceToEdge(x, y, section.Points[i - 1], section.Points[i]) * scale;
                if (!double.IsFinite(distance) || distance >= nearestDistance)
                    continue;

                nearestDistance = distance;
                nearest = section;
            }
        }

        Selection.Clear();
        if (nearest is not null && nearestDistance <= SelectReach)
            Selection.Add(nearest);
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
