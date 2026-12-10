using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public void PaintDraft(DrawingContext drawingContext)
    {
        if (!LinearToolOn())
        {
            NotePaintedDraft();
            return;
        }

        if (VertexSnap && Guidelines.Count > 0 && _frameWidth > 0 && _frameHeight > 0)
        {
            var guidePen = new Pen(Brushes.Green, 1 / ViewScale());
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

        if (DraftPoints.Count == 0)
        {
            NotePaintedDraft();
            PaintCrossingMark(drawingContext);
            return;
        }

        var scale = ViewScale();
        var pen = new Pen(Brushes.Black, _lineWidth / scale);
        pen.Freeze();
        PaintWalk(drawingContext, pen, DraftStroke());

        var markPen = new Pen(Brushes.Black, 1 / scale);
        markPen.Freeze();
        var size = VertexSquareViewPixels / scale;
        var half = size / 2;
        for (var i = 0; i < DraftPoints.Count; i++)
        {
            var point = DraftPoints[i];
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

        var page = ToPage(Mouse.GetPosition(this));
        var snapped = CrossingMark(page.X, page.Y);
        if (snapped is null && DraftPoints.Count == 0)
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
        if (DraftKind == BoxKind)
        {
            if (TryOpenBox(out var box))
                return box;

            return new GeometrySection();
        }

        var section = new GeometrySection();
        foreach (var point in DraftPoints)
            section.Points.Add(point);

        if (section.Points.Count == 0 || !TryRubber(out var rubber))
        {
            AddArcEdgeFlags(section);
            return section;
        }

        var liveThrough = _arcPhase == ArcEndPhase ? section.Points.Count - 1 : -1;
        var liveArc = liveThrough > 0 && _arcStartIndex >= 0 && _arcStartIndex + 1 == liveThrough;
        if (liveArc)
            section.Points.Add(rubber);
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
                section.EdgeFlags.Add(new GeometryEdgeFlag(0, section.EdgeFlags.Count, false));

            for (var i = 0; i < section.EdgeFlags.Count; i++)
            {
                var flag = section.EdgeFlags[i];
                if (flag.Ordinal == _arcStartIndex || flag.Ordinal == throughEdge)
                    section.EdgeFlags[i] = flag with { Flag = true };
            }
        }

        return section;
    }

    private bool TryOpenBox(out GeometrySection section)
    {
        section = new GeometrySection();
        if (DraftPoints.Count < 1)
            return false;

        GeometryPoint opposite;
        if (DraftPoints.Count >= 2)
            opposite = DraftPoints[1];
        else if (!IsMouseOver)
            return false;
        else
        {
            var page = ToPage(Mouse.GetPosition(this));
            opposite = BoxCorner(page.X, page.Y);
        }

        return WriteBox(section, DraftPoints[0], opposite);
    }

    public double OpenDraftLength(GeometryInstance instance, string pageId)
    {
        if (instance is null || string.IsNullOrEmpty(instance.Id) || string.IsNullOrEmpty(pageId))
            return 0;

        if (!LinearToolOn() || DraftPoints.Count == 0)
            return 0;

        if (!string.Equals(RecordInstanceId, instance.Id, StringComparison.Ordinal)
            || !string.Equals(CurrentDraft().PageId, pageId, StringComparison.Ordinal))
            return 0;

        return GeometryLength.Feet(DraftStroke(), SessionPageScale(pageId));
    }
}
