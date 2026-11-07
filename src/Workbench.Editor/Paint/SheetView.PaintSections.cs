using System.Windows;
using System.Windows.Media;

namespace Workbench.Editor;

public partial class SheetView
{
    public void PaintSections(DrawingContext drawingContext)
    {
        var plain = new Pen(Brushes.Black, 1);
        plain.Freeze();
        var chosen = new Pen(Brushes.Green, 1);
        chosen.Freeze();

        foreach (var section in Sections)
        {
            if (section.Points.Count < 2)
                continue;

            var pen = Selection.Contains(section) ? chosen : plain;
            for (var i = 1; i < section.Points.Count; i++)
            {
                var start = section.Points[i - 1];
                var end = section.Points[i];
                drawingContext.DrawLine(pen, new Point(start.X, start.Y), new Point(end.X, end.Y));
            }
        }
    }
}
