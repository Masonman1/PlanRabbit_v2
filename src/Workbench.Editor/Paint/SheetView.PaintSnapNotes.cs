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

            if (TryLiveDragRect(section, out var box) || (!DraggingSectionPoint(section) && TryStoredBox(section, out box)))
            {
                NoteSnapBox(box);
                continue;
            }

            foreach (var step in GeometryLength.Walk(section.Points, section.EdgeFlags))
            {
                if (step.Arc)
                {
                    NoteArcEdge(
                        DragPoint(section, step.Edge),
                        DragPoint(section, step.Edge + 1),
                        DragPoint(section, step.Edge + 2));
                    continue;
                }

                var start = DragPoint(section, step.Edge);
                var end = DragPoint(section, step.Edge + 1);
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
        var liveThrough = _arcPhase == ArcEndPhase ? Draft.Points.Count - 1 : -1;
        for (var i = 1; i < Draft.Points.Count; i++)
        {
            if (i == liveThrough && i == _arcStartIndex + 1 && Draft.RubberBandEnd is not null)
                continue;

            if (DraftPointEndsArc(i) && i >= 2)
            {
                NoteArcEdge(Draft.Points[i - 2], Draft.Points[i - 1], Draft.Points[i]);
                continue;
            }

            if (i + 1 < Draft.Points.Count && DraftPointEndsArc(i + 1))
                continue;

            NoteSnapEdge(Draft.Points[i - 1], Draft.Points[i]);
        }

        if (Draft.RubberBandEnd is GeometryPoint rubberBandEnd)
        {
            if (liveThrough >= 0 && _arcStartIndex >= 0 && _arcStartIndex < liveThrough)
            {
                var arcStart = Draft.Points[_arcStartIndex];
                var through = Draft.Points[liveThrough];
                var arcEnd = ArcEndHitsStart(rubberBandEnd.X, rubberBandEnd.Y) ? arcStart : rubberBandEnd;
                NoteArcEdge(arcStart, through, arcEnd);
            }
            else
            {
                NoteSnapEdge(Draft.Points[^1], rubberBandEnd);
            }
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
        var points = BoxPoints(box);
        if (points is null)
            return;

        for (var i = 1; i < points.Count; i++)
        {
            NoteSnapVertex(points[i - 1]);
            NoteSnapEdge(points[i - 1], points[i]);
        }
    }

    private List<GeometryPoint>? BoxPoints(Rect box)
    {
        if (_openBox is GeometrySection open && GuideBoxMatches(open, box))
            return open.Points;

        var written = new GeometrySection();
        if (!WriteBox(written, new GeometryPoint(box.Left, box.Top), new GeometryPoint(box.Right, box.Bottom)))
            return null;

        return written.Points;
    }

    private static bool GuideBoxMatches(GeometrySection section, Rect box)
    {
        var points = section.Points;
        if (points.Count != 5)
            return false;

        var first = points[0];
        var opposite = points[2];
        var rect = RectFromCorners(first.X, first.Y, opposite.X, opposite.Y);
        return rect.Left == box.Left
            && rect.Right == box.Right
            && rect.Top == box.Top
            && rect.Bottom == box.Bottom;
    }
}
