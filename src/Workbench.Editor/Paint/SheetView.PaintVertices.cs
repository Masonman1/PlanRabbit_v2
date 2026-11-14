using System.Windows;
using System.Windows.Media;
using Workbench.Data;

namespace Workbench.Editor;

public partial class SheetView
{
    public void PaintVertices(DrawingContext drawingContext)
    {
        var scale = ViewScale();

        var pen = new Pen(Brushes.Black, new AppPreference().ReadLineWidth() / scale);
        pen.Freeze();
        var size = VertexSquareViewPixels / scale;
        var half = size / 2;
        TryHoveredStoredPoint(scale, out var hovered, out var hoveredIndex, out var hoveredDistance);
        TryLiveDragHover(scale, out var liveIndex, out var liveDistance);

        foreach (var section in Sections)
        {
            if (section.Points.Count < 2)
                continue;

            if (InstanceHidden(section))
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
}
