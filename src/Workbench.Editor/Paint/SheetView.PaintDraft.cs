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
            NoteArmedGuidelines();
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
            NoteArmedGuidelines();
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
                NoteSnapBox(box);
            }
        }
        else
        {
            PaintOpenLine(drawingContext, pen);
        }

        ReadCalibrateView(out var scale, out _, out _);
        if (scale <= 0 || !double.IsFinite(scale))
            scale = 1;

        var markPen = new Pen(Brushes.Black, 1 / scale);
        markPen.Freeze();
        var size = VertexSquareViewPixels / scale;
        var half = size / 2;
        for (var i = 0; i < Draft.Points.Count; i++)
        {
            var point = Draft.Points[i];
            var mark = new Rect(point.X - half, point.Y - half, size, size);
            drawingContext.DrawRectangle(Brushes.White, markPen, mark);
            if (!DraftGuideThrough(i))
                NoteSnapVertex(point);
        }

        NoteArmedGuidelines();
        PaintCrossingMark(drawingContext);
    }

    private void PaintCrossingMark(DrawingContext drawingContext)
    {
        if (!IsMouseOver)
            return;

        var page = ViewToPage(Mouse.GetPosition(this));
        if (CrossingMark(page.X, page.Y) is not GeometryPoint crossing)
            return;

        ReadCalibrateView(out var scale, out _, out _);
        if (scale <= 0 || !double.IsFinite(scale))
            scale = 1;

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
            NoteSnapEdge(start, end);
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
                NoteSnapEdge(last, rubberBandEnd);
            }
        }
    }

    private bool TryOpenBox(out GeometryPoint first, out GeometryPoint opposite)
    {
        first = Draft.Points[0];
        opposite = default;
        if (Draft.Points.Count >= 2)
        {
            opposite = Draft.Points[1];
            return first.X != opposite.X && first.Y != opposite.Y;
        }

        if (!IsMouseOver)
            return false;

        var page = ViewToPage(Mouse.GetPosition(this));
        opposite = BoxCorner(page.X, page.Y);
        return first.X != opposite.X && first.Y != opposite.Y;
    }

    private static Rect BoxRect(GeometryPoint first, GeometryPoint opposite)
    {
        return new Rect(
            new Point(Math.Min(first.X, opposite.X), Math.Min(first.Y, opposite.Y)),
            new Point(Math.Max(first.X, opposite.X), Math.Max(first.Y, opposite.Y)));
    }
}
