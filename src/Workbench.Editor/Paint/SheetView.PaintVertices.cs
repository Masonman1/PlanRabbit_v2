using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public void PaintVertices(DrawingContext drawingContext)
    {
        ReadCalibrateView(out var scale, out _, out _);
        if (scale <= 0 || !double.IsFinite(scale))
            scale = 1;

        var pen = new Pen(Brushes.Black, 1 / scale);
        pen.Freeze();
        var size = 8 / scale;
        var half = size / 2;
        TryHoveredStoredPoint(scale, out var hovered, out var hoveredIndex);

        foreach (var section in Sections)
        {
            if (section.Points.Count < 2)
                continue;

            var selected = Selection.Contains(section);
            for (var i = 0; i < section.Points.Count; i++)
            {
                var point = DragPoint(section, i);
                var fill = Brushes.White;
                if (selected)
                    fill = Brushes.Green;
                if (ReferenceEquals(section, hovered) && i == hoveredIndex)
                    fill = Brushes.Orange;

                var mark = new Rect(point.X - half, point.Y - half, size, size);
                drawingContext.DrawRectangle(fill, pen, mark);
            }
        }
    }

    private void TryHoveredStoredPoint(double scale, out GeometrySection? section, out int index)
    {
        section = null;
        index = -1;
        if (!IsMouseOver)
            return;

        var page = ViewToPage(Mouse.GetPosition(this));
        var nearest = double.PositiveInfinity;
        foreach (var candidate in Sections)
        {
            if (candidate.Points.Count < 2)
                continue;

            for (var i = 0; i < candidate.Points.Count; i++)
            {
                var point = candidate.Points[i];
                var dx = (point.X - page.X) * scale;
                var dy = (point.Y - page.Y) * scale;
                if (!double.IsFinite(dx) || !double.IsFinite(dy))
                    continue;

                if (Math.Abs(dx) > 4 || Math.Abs(dy) > 4)
                    continue;

                var distance = (dx * dx) + (dy * dy);
                if (distance > nearest)
                    continue;

                nearest = distance;
                section = candidate;
                index = i;
            }
        }
    }
}
