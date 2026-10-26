using System.Windows;
using System.Windows.Media;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public void PaintDraft(DrawingContext drawingContext)
    {
        if (ArmedToolId != LinearToolId || Draft.Points.Count == 0)
            return;

        var pen = new Pen(Brushes.Black, 1);
        pen.Freeze();

        for (var i = 1; i < Draft.Points.Count; i++)
        {
            var start = Draft.Points[i - 1];
            var end = Draft.Points[i];
            drawingContext.DrawLine(pen, new Point(start.X, start.Y), new Point(end.X, end.Y));
        }

        if (Draft.RubberBandEnd is GeometryPoint rubberBandEnd)
        {
            var last = Draft.Points[^1];
            drawingContext.DrawLine(
                pen,
                new Point(last.X, last.Y),
                new Point(rubberBandEnd.X, rubberBandEnd.Y));
        }
    }
}
