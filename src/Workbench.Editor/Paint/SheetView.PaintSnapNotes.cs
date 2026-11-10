using System.Windows;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private void NotePaintedSections()
    {
        BeginSnapCandidates();
        foreach (var section in Sections)
        {
            if (section.Points.Count < 2)
                continue;

            var points = section.Points;
            foreach (var step in GeometryLength.Walk(points, section.EdgeFlags, section.Closed))
            {
                if (step.Arc)
                {
                    NoteArcEdge(
                        DragPoint(section, step.Edge),
                        DragPoint(section, step.Edge + 1),
                        DragPoint(section, step.Edge + 2));
                    continue;
                }

                var endIndex = step.Edge + 1 < points.Count ? step.Edge + 1 : 0;
                var start = DragPoint(section, step.Edge);
                var end = DragPoint(section, endIndex);
                NoteSnapVertex(start);
                NoteSnapVertex(end);
                NoteSnapEdge(start, end);
            }
        }
    }

    private void NotePaintedDraft()
    {
        if (ArmedToolId != LinearToolId || Draft.Points.Count == 0)
        {
            NoteArmedGuidelines();
            return;
        }

        if (DraftKind == BoxKind)
        {
            if (TryOpenBox(out var first, out var opposite))
                NoteSnapBox(BoxRect(first, opposite));
        }
        else
        {
            NoteOpenLine();
        }

        for (var i = 0; i < Draft.Points.Count; i++)
        {
            if (!DraftGuideThrough(i))
                NoteSnapVertex(Draft.Points[i]);
        }

        NoteArmedGuidelines();
    }

    private void NoteOpenLine()
    {
        var stroke = DraftStroke();
        var points = stroke.Points;
        foreach (var step in GeometryLength.Walk(points, stroke.EdgeFlags, stroke.Closed))
        {
            if (step.Arc)
            {
                NoteArcEdge(points[step.Edge], points[step.Edge + 1], points[step.Edge + 2]);
                continue;
            }

            var end = step.Edge + 1 < points.Count ? points[step.Edge + 1] : points[0];
            NoteSnapEdge(points[step.Edge], end);
        }
    }

    private void NoteArcEdge(GeometryPoint start, GeometryPoint through, GeometryPoint end)
    {
        if (start.X == end.X && start.Y == end.Y)
        {
            if (!TryFullCircle(start, through, out _, out _))
                return;

            NoteSnapVertex(start);
            NoteSnapArc(start, through, end);
            return;
        }

        if (!TryArcGeometry(start, through, end, out _))
        {
            NoteSnapVertex(start);
            NoteSnapVertex(through);
            NoteSnapVertex(end);
            NoteSnapEdge(start, through);
            NoteSnapEdge(through, end);
            return;
        }

        NoteSnapVertex(start);
        NoteSnapVertex(end);
        NoteSnapArc(start, through, end);
    }

    private void NoteSnapBox(Rect box)
    {
        var written = new GeometrySection();
        if (!WriteBox(written, new GeometryPoint(box.Left, box.Top), new GeometryPoint(box.Right, box.Bottom)))
            return;

        var points = written.Points;
        foreach (var step in GeometryLength.Walk(points, written.EdgeFlags, written.Closed))
        {
            var end = step.Edge + 1 < points.Count ? points[step.Edge + 1] : points[0];
            NoteSnapVertex(points[step.Edge]);
            NoteSnapEdge(points[step.Edge], end);
        }
    }
}
