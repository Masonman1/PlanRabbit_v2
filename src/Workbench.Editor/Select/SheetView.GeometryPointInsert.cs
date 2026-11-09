using System.Data.Common;
using System.IO;
using System.Windows;
using System.Windows.Input;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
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
        if (HitDragVertex(x, y, out _, out _))
            return false;

        if (!TryNearestSection(x, y, out section) || section is null || _nearestEdge < 0)
            return false;

        edge = _nearestEdge;
        point = _nearestEdgePoint;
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
        foreach (var step in GeometryLength.Walk(section.Points, section.EdgeFlags))
        {
            if (!step.Arc)
                continue;

            if (edge == step.Edge || edge == step.Edge + 1)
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

}
