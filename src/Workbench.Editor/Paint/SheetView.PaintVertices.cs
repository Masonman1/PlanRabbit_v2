using System.Windows;
using System.Windows.Media;

namespace Workbench.Editor;

public partial class SheetView
{
    public void PaintVertices(DrawingContext drawingContext)
    {
        var pen = new Pen(Brushes.Black, 1);
        pen.Freeze();

        foreach (var section in Sections)
        {
            if (section.Points.Count < 2)
                continue;

            foreach (var point in section.Points)
            {
                var mark = new Rect(point.X - 4, point.Y - 4, 8, 8);
                drawingContext.DrawRectangle(Brushes.White, pen, mark);
            }
        }
    }
}
