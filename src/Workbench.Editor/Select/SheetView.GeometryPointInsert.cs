using System.Data.Common;
using System.IO;
using System.Windows;
using System.Windows.Input;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private const double PointInsertVertexHit = 10;

    private const double PointInsertEdgeHit = 8;

    private bool _pointInsertHooked;

    public bool GeometryPointInsert(double x, double y)
    {
        if (ArmedToolId.Length > 0)
            return false;

        if (!HitInsertEdge(x, y, out var section, out var edge, out var point) || section is null)
            return false;

        var snapshot = CopyInsertSection(section);
        if (!InsertEditedPoint(section, edge, point))
            return false;
        if (!CommitInsertSection(section, snapshot))
        {
            CopyInsertOnto(section, snapshot);
            return false;
        }

        _pageStroke?.InvalidateVisual();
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

        var page = ViewToPage(view);
        if (!GeometryPointInsert(page.X, page.Y))
            return;

        e.Handled = true;
    }

    private bool HitInsertEdge(double x, double y, out GeometrySection? section, out int edge, out GeometryPoint point)
    {
        section = null;
        edge = -1;
        point = default;
        if (!InsertFinite(x, y) || HitInsertVertex(x, y))
            return false;

        var scale = InsertViewScale();
        var best = double.PositiveInfinity;
        GeometrySection? found = null;
        var foundEdge = -1;
        GeometryPoint foundPoint = default;
        foreach (var candidate in Sections)
        {
            if (candidate.Points.Count < 2)
                continue;

            var index = 1;
            while (index < candidate.Points.Count)
            {
                if (index + 1 < candidate.Points.Count && ArcEdgePair(candidate.EdgeFlags, index - 1))
                {
                    NoteSweep(candidate, index);
                    index += 2;
                    continue;
                }

                NoteChord(candidate, index - 1, candidate.Points[index - 1], candidate.Points[index]);
                index++;
            }
        }

        if (found is null || best > PointInsertEdgeHit)
            return false;

        section = found;
        edge = foundEdge;
        point = foundPoint;
        return true;

        void NoteSweep(GeometrySection candidate, int at)
        {
            var start = candidate.Points[at - 1];
            var through = candidate.Points[at];
            var end = candidate.Points[at + 1];
            if (TryInteriorSweep(x, y, start, through, end, out var measured, out var projected, out var offset, out var sweep))
            {
                var distance = sweep * scale;
                if (!double.IsFinite(distance) || distance >= best)
                    return;

                best = distance;
                found = candidate;
                foundEdge = at - 1 + offset;
                foundPoint = projected;
                return;
            }

            if (measured)
                return;

            NoteChord(candidate, at - 1, start, through);
            NoteChord(candidate, at, through, end);
        }

        void NoteChord(GeometrySection candidate, int at, GeometryPoint start, GeometryPoint end)
        {
            if (!TryProject(x, y, start, end, out var t, out var projected))
                return;

            if (t <= 0 || t >= 1)
                return;

            var dx = x - projected.X;
            var dy = y - projected.Y;
            var distance = Math.Sqrt((dx * dx) + (dy * dy)) * scale;
            if (!double.IsFinite(distance) || distance >= best)
                return;

            best = distance;
            found = candidate;
            foundEdge = at;
            foundPoint = projected;
        }
    }

    private bool HitInsertVertex(double x, double y)
    {
        var best = double.PositiveInfinity;
        foreach (var candidate in Sections)
        {
            foreach (var vertex in candidate.Points)
            {
                var dx = vertex.X - x;
                var dy = vertex.Y - y;
                var distance = Math.Sqrt((dx * dx) + (dy * dy)) * InsertViewScale();
                if (distance < best)
                    best = distance;
            }
        }

        return double.IsFinite(best) && best <= PointInsertVertexHit;
    }

    private double InsertViewScale()
    {
        ReadCalibrateView(out var scale, out _, out _);
        if (scale <= 0 || !double.IsFinite(scale))
            return 1;

        return scale;
    }

    private static bool TryInteriorSweep(
        double x,
        double y,
        GeometryPoint start,
        GeometryPoint through,
        GeometryPoint end,
        out bool measured,
        out GeometryPoint projected,
        out int edgeOffset,
        out double distance)
    {
        measured = GeometryLength.TrySweep(
            x,
            y,
            start,
            through,
            end,
            out projected,
            out edgeOffset,
            out var along,
            out distance);
        if (!measured)
            return false;

        return along > 0 && along < 1 && double.IsFinite(distance);
    }

    private static bool TryProject(
        double x,
        double y,
        GeometryPoint start,
        GeometryPoint end,
        out double t,
        out GeometryPoint projected)
    {
        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        var lengthSquared = (dx * dx) + (dy * dy);
        if (lengthSquared == 0)
        {
            t = 0;
            projected = start;
            return false;
        }

        t = ((x - start.X) * dx + (y - start.Y) * dy) / lengthSquared;
        projected = new GeometryPoint(start.X + (t * dx), start.Y + (t * dy));
        return true;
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

        var flags = new List<bool>();
        var edges = section.Points.Count - 1;
        for (var i = 0; i < edges; i++)
        {
            if (i == edge)
            {
                flags.Add(false);
                flags.Add(false);
                continue;
            }

            flags.Add(i < section.EdgeFlags.Count && section.EdgeFlags[i]);
        }

        section.Points.Insert(edge + 1, point);
        section.EdgeFlags.Clear();
        section.EdgeFlags.AddRange(flags);
        return true;
    }

    private static bool TryArcStart(GeometrySection section, int edge, out int arc)
    {
        arc = -1;
        var edges = section.Points.Count - 1;
        var index = 0;
        while (index < edges)
        {
            if (index + 2 < section.Points.Count && ArcEdgePair(section.EdgeFlags, index))
            {
                if (edge == index || edge == index + 1)
                {
                    arc = index;
                    return true;
                }

                index += 2;
                continue;
            }

            index++;
        }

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
        var flags = new List<bool>();
        var edges = section.Points.Count - 1;
        var index = 0;
        while (index < edges)
        {
            if (index == arc)
            {
                points.Add(start);
                if (straightAtStart)
                {
                    points.Add(point);
                    points.Add(kept);
                    flags.Add(false);
                    flags.Add(true);
                    flags.Add(true);
                }
                else
                {
                    points.Add(kept);
                    points.Add(point);
                    flags.Add(true);
                    flags.Add(true);
                    flags.Add(false);
                }

                index += 2;
                continue;
            }

            points.Add(section.Points[index]);
            flags.Add(index < section.EdgeFlags.Count && section.EdgeFlags[index]);
            index++;
        }

        points.Add(section.Points[edges]);
        section.Points.Clear();
        section.Points.AddRange(points);
        section.EdgeFlags.Clear();
        section.EdgeFlags.AddRange(flags);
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
        return InsertPointFinite(kept)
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
        centerX = 0;
        centerY = 0;
        radius = 0;
        startAngle = 0;
        sweep = 0;
        clockwise = false;
        if (!InsertPointFinite(start) || !InsertPointFinite(through) || !InsertPointFinite(end))
            return false;

        if (start.X == end.X && start.Y == end.Y)
        {
            var dx = through.X - start.X;
            var dy = through.Y - start.Y;
            var diameter = Math.Sqrt((dx * dx) + (dy * dy));
            if (diameter <= 0 || !double.IsFinite(diameter))
                return false;

            centerX = (start.X + through.X) / 2;
            centerY = (start.Y + through.Y) / 2;
            radius = diameter / 2;
            startAngle = Math.Atan2(start.Y - centerY, start.X - centerX);
            var throughTurn = PositiveTurn(Math.Atan2(through.Y - centerY, through.X - centerX) - startAngle);
            if (throughTurn == 0 || !double.IsFinite(throughTurn))
                return false;

            sweep = Math.PI * 2;
            clockwise = true;
            return true;
        }

        if (start.X == through.X && start.Y == through.Y)
            return false;

        if (through.X == end.X && through.Y == end.Y)
            return false;

        var determinant = 2 * ((start.X * (through.Y - end.Y))
            + (through.X * (end.Y - start.Y))
            + (end.X * (start.Y - through.Y)));
        if (!double.IsFinite(determinant) || Math.Abs(determinant) < 1e-6)
            return false;

        var startSq = (start.X * start.X) + (start.Y * start.Y);
        var throughSq = (through.X * through.X) + (through.Y * through.Y);
        var endSq = (end.X * end.X) + (end.Y * end.Y);
        centerX = ((startSq * (through.Y - end.Y))
            + (throughSq * (end.Y - start.Y))
            + (endSq * (start.Y - through.Y))) / determinant;
        centerY = ((startSq * (end.X - through.X))
            + (throughSq * (start.X - end.X))
            + (endSq * (through.X - start.X))) / determinant;
        var radiusX = start.X - centerX;
        var radiusY = start.Y - centerY;
        radius = Math.Sqrt((radiusX * radiusX) + (radiusY * radiusY));
        if (radius <= 0 || !double.IsFinite(radius) || !double.IsFinite(centerX) || !double.IsFinite(centerY))
            return false;

        startAngle = Math.Atan2(start.Y - centerY, start.X - centerX);
        var throughDelta = PositiveTurn(Math.Atan2(through.Y - centerY, through.X - centerX) - startAngle);
        var endDelta = PositiveTurn(Math.Atan2(end.Y - centerY, end.X - centerX) - startAngle);
        if (throughDelta == 0 || endDelta == 0)
            return false;

        if (throughDelta <= endDelta)
        {
            clockwise = true;
            sweep = endDelta;
        }
        else
        {
            clockwise = false;
            sweep = (Math.PI * 2) - endDelta;
        }

        return double.IsFinite(sweep) && sweep > 0;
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
        if (clockwise)
        {
            if (turn <= sweep || sweep >= Math.PI * 2)
            {
                param = turn;
                return true;
            }

            param = 0;
            return false;
        }

        var endTurn = (Math.PI * 2) - sweep;
        if (turn == 0 || turn >= endTurn)
        {
            param = turn == 0 ? 0 : (Math.PI * 2) - turn;
            return true;
        }

        param = 0;
        return false;
    }

    private static GeometryPoint InsertPointAt(
        double centerX,
        double centerY,
        double radius,
        double startAngle,
        double param,
        bool clockwise)
    {
        var angle = clockwise ? startAngle + param : startAngle - param;
        return new GeometryPoint(
            centerX + (radius * Math.Cos(angle)),
            centerY + (radius * Math.Sin(angle)));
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

    private static bool InsertPointFinite(GeometryPoint point)
    {
        return double.IsFinite(point.X) && double.IsFinite(point.Y);
    }

    private bool CommitInsertSection(GeometrySection section, GeometrySection snapshot)
    {
        var store = JobGeometryStore();
        if (store is null)
            return false;

        var rate = FeetPerPaperInch(section.PageId);
        double? scale = rate == 0 ? null : rate;
        GeometryInstance? instance = null;
        try
        {
            instance = InstanceForInsert(store, snapshot);
            if (instance is null)
                return false;

            // Write the replacement before deleting the old row so the last section keeps its instance.
            store.WriteSection(instance, section, scale);
            store.DeleteSection(instance.Id, snapshot);
            return true;
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            if (instance is not null)
                DropInsertRow(store, instance.Id, section);

            return false;
        }
    }

    private static void DropInsertRow(GeometryStore store, string instanceId, GeometrySection section)
    {
        try
        {
            store.DeleteSection(instanceId, section);
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
        }
    }

    private static GeometryInstance? InstanceForInsert(GeometryStore store, GeometrySection section)
    {
        foreach (var instance in store.LoadJob())
        {
            foreach (var stored in instance.Sections)
            {
                if (SameStoredSection(stored, section))
                    return instance;
            }
        }

        return null;
    }

    private static GeometrySection CopyInsertSection(GeometrySection section)
    {
        var copy = new GeometrySection
        {
            PageId = section.PageId,
            Length = section.Length
        };
        foreach (var point in section.Points)
            copy.Points.Add(point);
        foreach (var flag in section.EdgeFlags)
            copy.EdgeFlags.Add(flag);
        return copy;
    }

    private static void CopyInsertOnto(GeometrySection target, GeometrySection source)
    {
        target.PageId = source.PageId;
        target.Length = source.Length;
        target.Points.Clear();
        foreach (var point in source.Points)
            target.Points.Add(point);
        target.EdgeFlags.Clear();
        foreach (var flag in source.EdgeFlags)
            target.EdgeFlags.Add(flag);
    }

    private static bool InsertFinite(double x, double y)
    {
        return double.IsFinite(x) && double.IsFinite(y);
    }
}
