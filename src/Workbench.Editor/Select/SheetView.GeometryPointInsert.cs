using System.Windows;
using System.Windows.Input;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private bool _pointInsertHooked;

    public bool GeometryPointInsert(double x, double y)
    {
        if (ArmedToolId.Length > 0)
            return false;

        if (!HitInsertEdge(x, y, out var section, out var edgePoint, out var point) || section is null)
            return false;

        var edge = section.PointIndex(edgePoint);
        if (edge < 0)
            return false;

        var snapshot = CopyInsertSection(section);
        if (!InsertEditedPoint(section, edge, point))
            return false;
        if (!SectionCommit(snapshot, section))
        {
            CopyInsertOnto(section, snapshot);
            return false;
        }

        InvalidateOverlay();
        if (Window.GetWindow(this) is MainWindow host)
            host.RefreshInstanceLists();
        return true;
    }

    private void ArmPointInsert()
    {
        if (_pointInsertHooked)
            return;

        _pointInsertHooked = true;
        PreviewMouseLeftButtonDown += OnPointInsertMouse;
    }

    private void OnPointInsertMouse(object sender, MouseButtonEventArgs e)
    {
        if (e.Handled || e.ChangedButton != MouseButton.Left || e.ClickCount < 2)
            return;

        if (ArmedToolId.Length > 0)
            return;

        var view = e.GetPosition(this);
        if (_calibrating || OnLegendOverlay(view))
            return;

        var page = ToPage(view);
        if (!GeometryPointInsert(page.X, page.Y))
            return;

        e.Handled = true;
    }

    private bool HitInsertEdge(double x, double y, out GeometrySection? section, out GeometryPoint edgePoint, out GeometryPoint point)
    {
        return EdgeHit(x, y, out section, out edgePoint, out point);
    }

    private static bool InsertEditedPoint(GeometrySection section, int edge, GeometryPoint point)
    {
        if (TryArcStart(section, edge, out var arc))
        {
            if (TrySweepOffset(section, arc, point, out var arcOffset))
                return ShortenArc(section, arc, point, arcOffset);

            if (InsertArcMeasures(section, arc))
                return false;
        }

        FlagSplit(section, edge, point, false);
        return true;
    }

    private static bool TryArcStart(GeometrySection section, int edge, out int arc)
    {
        var edgePoint = section.Points[edge];
        foreach (var step in GeometryLength.Walk(section.Points, section.EdgeFlags, section.Closed))
        {
            if (!step.Arc)
                continue;

            var start = section.Points[step.Edge];
            var through = section.Points[step.Edge + 1];
            if (edgePoint.SameKey(start) || edgePoint.SameKey(through))
            {
                arc = step.Edge;
                return true;
            }
        }

        arc = -1;
        return false;
    }

    private static bool TrySweepOffset(GeometrySection section, int arc, GeometryPoint point, out int arcOffset)
    {
        arcOffset = -1;
        var measured = GeometryLength.TrySweep(
            point.X,
            point.Y,
            section.Points[arc],
            section.Points[arc + 1],
            section.Points[arc + 2],
            out var projected,
            out arcOffset,
            out var along,
            out _);
        if (!measured || along <= 0 || along >= 1 || arcOffset is not 0 and not 1)
            return false;

        return InsertSpan(projected, point) <= 1e-6;
    }

    private static bool InsertArcMeasures(GeometrySection section, int arc)
    {
        return TryInsertCircle(
            section.Points[arc],
            section.Points[arc + 1],
            section.Points[arc + 2],
            out _,
            out _,
            out _,
            out _,
            out _,
            out _);
    }

    private static bool ShortenArc(GeometrySection section, int arc, GeometryPoint point, int arcOffset)
    {
        var start = section.Points[arc];
        var through = section.Points[arc + 1];
        var end = section.Points[arc + 2];
        // An equal distance uses the start, so that side is the straight edge.
        var straightAtStart = NearerStart(point, start, end);
        if (!TryKeptThrough(start, through, end, point, arcOffset, straightAtStart, out var kept))
            return false;

        var points = new List<GeometryPoint>();
        var flags = new List<GeometryEdgeFlag>();
        var sectionId = section.Points.Count == 0 ? 0 : section.Points[0].SectionId;
        GeometryEdgeFlag Mark(bool value)
        {
            return new GeometryEdgeFlag(sectionId, flags.Count, value);
        }

        foreach (var step in GeometryLength.Walk(section.Points, section.EdgeFlags, section.Closed))
        {
            if (step.Edge == arc)
            {
                points.Add(start);
                if (straightAtStart)
                {
                    points.Add(new GeometryPoint(sectionId, 0, point.X, point.Y));
                    points.Add(new GeometryPoint(sectionId, 0, kept.X, kept.Y));
                    flags.Add(Mark(false));
                    flags.Add(Mark(true));
                    flags.Add(Mark(true));
                }
                else
                {
                    points.Add(new GeometryPoint(sectionId, 0, kept.X, kept.Y));
                    points.Add(new GeometryPoint(sectionId, 0, point.X, point.Y));
                    flags.Add(Mark(true));
                    flags.Add(Mark(true));
                    flags.Add(Mark(false));
                }

                continue;
            }

            if (step.Edge + 1 >= section.Points.Count)
                continue;

            if (step.Arc)
            {
                points.Add(section.Points[step.Edge]);
                points.Add(section.Points[step.Edge + 1]);
                flags.Add(Mark(true));
                flags.Add(Mark(true));
                continue;
            }

            points.Add(section.Points[step.Edge]);
            flags.Add(Mark(GeometryLength.FlagAt(section.EdgeFlags, section.Points[step.Edge].Ordinal)));
        }

        points.Add(section.Points[^1]);
        section.Points.Clear();
        section.Points.AddRange(points);
        section.EdgeFlags.Clear();
        section.EdgeFlags.AddRange(flags);
        section.Renumber();
        return true;
    }

    private static bool TryKeptThrough(
        GeometryPoint start,
        GeometryPoint through,
        GeometryPoint end,
        GeometryPoint point,
        int arcOffset,
        bool straightAtStart,
        out GeometryPoint kept)
    {
        var throughOnKept = straightAtStart ? arcOffset == 0 : arcOffset == 1;
        if (throughOnKept)
        {
            kept = through;
            var far = straightAtStart ? end : start;
            return !SameInsertPoint(through, point) && !SameInsertPoint(through, far);
        }

        var spanStart = straightAtStart ? point : start;
        var spanEnd = straightAtStart ? end : point;
        return TryArcMidpoint(start, through, end, spanStart, spanEnd, out kept);
    }

    private static bool TryArcMidpoint(
        GeometryPoint start,
        GeometryPoint through,
        GeometryPoint end,
        GeometryPoint spanStart,
        GeometryPoint spanEnd,
        out GeometryPoint kept)
    {
        kept = default;
        if (!TryInsertCircle(start, through, end, out var centerX, out var centerY, out var radius, out var startAngle, out var sweep, out var clockwise))
            return false;

        if (!TryInsertParameter(spanStart, start, end, centerX, centerY, startAngle, sweep, clockwise, false, out var from))
            return false;

        if (!TryInsertParameter(spanEnd, start, end, centerX, centerY, startAngle, sweep, clockwise, true, out var to))
            return false;

        if (to <= from)
            return false;

        kept = InsertPointAt(centerX, centerY, radius, startAngle, (from + to) / 2, clockwise);
        return Finite(kept.X, kept.Y)
            && !SameInsertPoint(kept, spanStart)
            && !SameInsertPoint(kept, spanEnd);
    }

    private static bool TryInsertCircle(
        GeometryPoint start,
        GeometryPoint through,
        GeometryPoint end,
        out double centerX,
        out double centerY,
        out double radius,
        out double startAngle,
        out double sweep,
        out bool clockwise)
    {
        return GeometryLength.TryRead(
            start,
            through,
            end,
            out centerX,
            out centerY,
            out radius,
            out startAngle,
            out _,
            out sweep,
            out clockwise);
    }

    private static bool TryInsertParameter(
        GeometryPoint point,
        GeometryPoint arcStart,
        GeometryPoint arcEnd,
        double centerX,
        double centerY,
        double startAngle,
        double sweep,
        bool clockwise,
        bool atEnd,
        out double param)
    {
        if (atEnd && point.X == arcEnd.X && point.Y == arcEnd.Y)
        {
            param = sweep;
            return sweep > 0 && double.IsFinite(sweep);
        }

        if (point.X == arcStart.X && point.Y == arcStart.Y)
        {
            param = 0;
            return true;
        }

        var turn = PositiveTurn(Math.Atan2(point.Y - centerY, point.X - centerX) - startAngle);
        return GeometryLength.TryParam(turn, sweep, clockwise, out param);
    }

    private static GeometryPoint InsertPointAt(
        double centerX,
        double centerY,
        double radius,
        double startAngle,
        double param,
        bool clockwise)
    {
        return GeometryLength.PointAt(centerX, centerY, radius, startAngle, param, clockwise);
    }

    private static bool NearerStart(GeometryPoint point, GeometryPoint start, GeometryPoint end)
    {
        var startSpan = InsertSpan(point, start);
        var endSpan = InsertSpan(point, end);
        var limit = Math.Max(startSpan, endSpan) * 1e-9;
        return startSpan <= endSpan + limit;
    }

    private static double InsertSpan(GeometryPoint point, GeometryPoint end)
    {
        var dx = point.X - end.X;
        var dy = point.Y - end.Y;
        return (dx * dx) + (dy * dy);
    }

    private static bool SameInsertPoint(GeometryPoint left, GeometryPoint right)
    {
        return left.X == right.X && left.Y == right.Y;
    }

    private static GeometrySection CopyInsertSection(GeometrySection section)
    {
        var copy = new GeometrySection();
        SectionCopy.Copy(copy, section);
        return copy;
    }

    private static void CopyInsertOnto(GeometrySection target, GeometrySection source)
    {
        SectionCopy.Copy(target, source);
    }

}
