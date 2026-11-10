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
                var box = new GeometrySection();
                if (WriteBox(box, first, opposite))
                    PaintWalk(drawingContext, pen, box);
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
        PaintWalk(drawingContext, pen, DraftStroke());
    }

    private void PaintWalk(DrawingContext drawingContext, Pen pen, GeometrySection section)
    {
        var points = section.Points;
        foreach (var step in GeometryLength.Walk(points, section.EdgeFlags, section.Closed))
        {
            if (step.Arc)
            {
                DrawArcEdge(
                    drawingContext,
                    pen,
                    points[step.Edge],
                    points[step.Edge + 1],
                    points[step.Edge + 2]);
                continue;
            }

            var start = points[step.Edge];
            var end = step.Edge + 1 < points.Count ? points[step.Edge + 1] : points[0];
            drawingContext.DrawLine(pen, new Point(start.X, start.Y), new Point(end.X, end.Y));
        }
    }

    private GeometrySection DraftStroke()
    {
        var section = new GeometrySection();
        foreach (var point in Draft.Points)
            section.Points.Add(point);

        if (section.Points.Count == 0 || Draft.RubberBandEnd is not GeometryPoint rubber)
        {
            AddArcEdgeFlags(section);
            return section;
        }

        var liveThrough = _arcPhase == ArcEndPhase ? section.Points.Count - 1 : -1;
        var liveArc = liveThrough > 0 && _arcStartIndex >= 0 && _arcStartIndex + 1 == liveThrough;
        if (liveArc)
        {
            var arcStart = section.Points[_arcStartIndex];
            var arcEnd = ArcEndHitsStart(rubber.X, rubber.Y) ? arcStart : rubber;
            section.Points.Add(arcEnd);
        }
        else
        {
            var last = section.Points[^1];
            if (rubber.X != last.X || rubber.Y != last.Y)
                section.Points.Add(rubber);
        }

        AddArcEdgeFlags(section);
        if (liveArc && section.Points.Count >= _arcStartIndex + 3)
        {
            var throughEdge = _arcStartIndex + 1;
            while (section.EdgeFlags.Count <= throughEdge)
                section.EdgeFlags.Add(false);

            section.EdgeFlags[_arcStartIndex] = true;
            section.EdgeFlags[throughEdge] = true;
        }

        return section;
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
