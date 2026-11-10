using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public void PaintDraft(DrawingContext drawingContext)
    {
        if (ArmedToolId != LinearToolId)
        {
            NotePaintedDraft();
            return;
        }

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
        {
            NotePaintedDraft();
            PaintCrossingMark(drawingContext);
            return;
        }

        var pen = new Pen(Brushes.Black, 1);
        pen.Freeze();

        if (DraftKind == BoxKind)
        {
            if (TryOpenBox(out var first, out var opposite))
            {
                var box = BoxRect(first, opposite);
                drawingContext.DrawRectangle(null, pen, box);
            }
        }
        else
        {
            PaintOpenLine(drawingContext, pen);
        }

        var scale = ViewScale();

        var markPen = new Pen(Brushes.Black, 1 / scale);
        markPen.Freeze();
        var size = VertexSquareViewPixels / scale;
        var half = size / 2;
        for (var i = 0; i < Draft.Points.Count; i++)
        {
            var point = Draft.Points[i];
            var mark = new Rect(point.X - half, point.Y - half, size, size);
            drawingContext.DrawRectangle(Brushes.White, markPen, mark);
        }

        NotePaintedDraft();
        PaintCrossingMark(drawingContext);
    }

    private void PaintCrossingMark(DrawingContext drawingContext)
    {
        if (!IsMouseOver)
            return;

        var page = ViewToPage(Mouse.GetPosition(this));
        var snapped = CrossingMark(page.X, page.Y);
        if (snapped is null && Draft.Points.Count == 0)
        {
            var winner = SnapWinner(page.X, page.Y);
            if (winner.X != page.X || winner.Y != page.Y)
                snapped = winner;
        }

        if (snapped is not GeometryPoint crossing)
            return;

        var scale = ViewScale();

        var markPen = new Pen(Brushes.Black, 1 / scale);
        markPen.Freeze();
        var size = VertexSquareViewPixels / scale;
        var half = size / 2;
        var mark = new Rect(crossing.X - half, crossing.Y - half, size, size);
        drawingContext.DrawRectangle(Brushes.Red, markPen, mark);
    }

    private void PaintOpenLine(DrawingContext drawingContext, Pen pen)
    {
        var liveThrough = _arcPhase == ArcEndPhase ? Draft.Points.Count - 1 : -1;
        for (var i = 1; i < Draft.Points.Count; i++)
        {
            if (i == liveThrough && i == _arcStartIndex + 1 && Draft.RubberBandEnd is not null)
                continue;

            if (DraftPointEndsArc(i) && i >= 2)
            {
                DrawArcEdge(drawingContext, pen, Draft.Points[i - 2], Draft.Points[i - 1], Draft.Points[i]);
                continue;
            }

            if (i + 1 < Draft.Points.Count && DraftPointEndsArc(i + 1))
                continue;

            var start = Draft.Points[i - 1];
            var end = Draft.Points[i];
            drawingContext.DrawLine(pen, new Point(start.X, start.Y), new Point(end.X, end.Y));
        }

        if (Draft.RubberBandEnd is GeometryPoint rubberBandEnd)
        {
            if (liveThrough >= 0 && _arcStartIndex >= 0 && _arcStartIndex < liveThrough)
            {
                var arcStart = Draft.Points[_arcStartIndex];
                var through = Draft.Points[liveThrough];
                var arcEnd = ArcEndHitsStart(rubberBandEnd.X, rubberBandEnd.Y) ? arcStart : rubberBandEnd;
                DrawArcEdge(drawingContext, pen, arcStart, through, arcEnd);
            }
            else
            {
                var last = Draft.Points[^1];
                drawingContext.DrawLine(
                    pen,
                    new Point(last.X, last.Y),
                    new Point(rubberBandEnd.X, rubberBandEnd.Y));
            }
        }
    }

    private bool TryOpenBox(out GeometryPoint first, out GeometryPoint opposite)
    {
        first = Draft.Points[0];
        opposite = default;
        if (Draft.Points.Count >= 2)
            opposite = Draft.Points[1];
        else if (!IsMouseOver)
            return false;
        else
        {
            var page = ViewToPage(Mouse.GetPosition(this));
            opposite = BoxCorner(page.X, page.Y);
        }

        var box = new GeometrySection();
        return WriteBox(box, first, opposite);
    }

    private static Rect BoxRect(GeometryPoint first, GeometryPoint opposite)
    {
        return RectFromCorners(first.X, first.Y, opposite.X, opposite.Y);
    }
}
