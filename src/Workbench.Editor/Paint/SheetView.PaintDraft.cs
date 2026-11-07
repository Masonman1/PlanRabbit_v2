using System.Windows;
using System.Windows.Media;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public void PaintDraft(DrawingContext drawingContext)
    {
        if (ArmedToolId != LinearToolId)
            return;

        if (VertexSnap && Guidelines.Count > 0 && _frameWidth > 0 && _frameHeight > 0)
        {
            var guidePen = new Pen(Brushes.Green, 1);
            guidePen.Freeze();
            foreach (var vertex in Guidelines)
            {
                drawingContext.DrawLine(
                    guidePen,
                    new Point(vertex.X, 0),
                    new Point(vertex.X, _frameHeight));
                drawingContext.DrawLine(
                    guidePen,
                    new Point(0, vertex.Y),
                    new Point(_frameWidth, vertex.Y));
            }
        }

        if (Draft.Points.Count == 0)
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

        ReadCalibrateView(out var scale, out _, out _);
        if (scale <= 0 || !double.IsFinite(scale))
            scale = 1;

        var markPen = new Pen(Brushes.Black, 1 / scale);
        markPen.Freeze();
        var size = 8 / scale;
        var half = size / 2;
        foreach (var point in Draft.Points)
        {
            var mark = new Rect(point.X - half, point.Y - half, size, size);
            drawingContext.DrawRectangle(Brushes.White, markPen, mark);
        }
    }
}
