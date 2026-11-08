using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private const double VertexSquareViewPixels = 8;

    public void PaintVertices(DrawingContext drawingContext)
    {
        ReadCalibrateView(out var scale, out _, out _);
        if (scale <= 0 || !double.IsFinite(scale))
            scale = 1;

        var pen = new Pen(Brushes.Black, 1 / scale);
        pen.Freeze();
        var size = VertexSquareViewPixels / scale;
        var half = size / 2;
        TryHoveredStoredPoint(scale, out var hovered, out var hoveredIndex, out var hoveredDistance);
        TryLiveDragHover(scale, out var liveIndex, out var liveDistance);

        foreach (var section in Sections)
        {
            if (section.Points.Count < 2)
                continue;

            var selected = Selection.Contains(section);
            var liveSection = DraggingSectionPoint(section);
            for (var i = 0; i < section.Points.Count; i++)
            {
                var point = DragPoint(section, i);
                var fill = Brushes.White;
                if (selected)
                    fill = Brushes.Green;
                if (liveSection && i == liveIndex && liveDistance <= hoveredDistance)
                    fill = Brushes.Orange;
                else if (!liveSection && ReferenceEquals(section, hovered) && i == hoveredIndex && hoveredDistance < liveDistance)
                    fill = Brushes.Orange;

                var mark = new Rect(point.X - half, point.Y - half, size, size);
                drawingContext.DrawRectangle(fill, pen, mark);
            }
        }
    }

    private bool TryLiveDragHover(double scale, out int index, out double nearest)
    {
        index = -1;
        nearest = double.PositiveInfinity;
        if (_vertexDragSection is not GeometrySection section || !DraggingSectionPoint(section))
            return false;

        if (section.Points.Count < 2)
            return false;

        for (var i = 0; i < section.Points.Count; i++)
        {
            var distance = HoverDistance(DragPoint(section, i), scale);
            if (distance >= nearest)
                continue;

            nearest = distance;
            index = i;
        }

        return index >= 0;
    }

    private void TryHoveredStoredPoint(double scale, out GeometrySection? section, out int index, out double nearest)
    {
        section = null;
        index = -1;
        nearest = double.PositiveInfinity;
        if (!IsMouseOver)
            return;

        foreach (var candidate in Sections)
        {
            if (candidate.Points.Count < 2 || DraggingSectionPoint(candidate))
                continue;

            for (var i = 0; i < candidate.Points.Count; i++)
            {
                var distance = HoverDistance(candidate.Points[i], scale);
                if (distance >= nearest)
                    continue;

                nearest = distance;
                section = candidate;
                index = i;
            }
        }
    }

    private double HoverDistance(GeometryPoint point, double scale)
    {
        if (!IsMouseOver)
            return double.PositiveInfinity;

        var page = ViewToPage(Mouse.GetPosition(this));
        var dx = (point.X - page.X) * scale;
        var dy = (point.Y - page.Y) * scale;
        if (!double.IsFinite(dx) || !double.IsFinite(dy))
            return double.PositiveInfinity;

        if (Math.Abs(dx) > 4 || Math.Abs(dy) > 4)
            return double.PositiveInfinity;

        return (dx * dx) + (dy * dy);
    }
}
