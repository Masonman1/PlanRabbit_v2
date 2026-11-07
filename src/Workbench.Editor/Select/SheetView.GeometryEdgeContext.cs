using System.Data.Common;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private const double EdgeContextVertexHit = 10;

    private const double EdgeContextEdgeHit = 8;

    private bool _edgeContextHooked;

    public bool GeometryEdgeArc(double x, double y)
    {
        if (ArmedToolId.Length > 0)
            return false;

        if (!HitContextEdge(x, y, out var section, out var edge, out var point) || section is null)
            return false;

        var through = ArcThrough(section.Points[edge], section.Points[edge + 1], point);
        var snapshot = CopyEdgeSection(section);
        InsertArcPoint(section, edge, through);
        if (!CommitEdgeSection(section, snapshot))
        {
            CopyEdgeOnto(section, snapshot);
            return false;
        }

        _pageStroke?.InvalidateVisual();
        if (Window.GetWindow(this) is MainWindow host)
            host.RefreshInstanceLists();
        return true;
    }

    private void ArmEdgeContext()
    {
        if (_edgeContextHooked)
            return;

        _edgeContextHooked = true;
        PreviewMouseRightButtonUp += OnEdgeContextUp;
    }

    private void OnEdgeContextUp(object sender, MouseButtonEventArgs e)
    {
        if (e.Handled || e.ChangedButton != MouseButton.Right)
            return;

        if (ArmedToolId.Length > 0)
            return;

        var view = e.GetPosition(this);
        if (OnLegendOverlay(view))
            return;

        var page = ViewToPage(view);
        if (HitEdgeVertex(page.X, page.Y) || !HitContextEdge(page.X, page.Y, out _, out _, out _))
            return;

        var menu = new ContextMenu();
        var add = new MenuItem { Header = "Add point" };
        add.Click += (_, _) => GeometryPointInsert(page.X, page.Y);
        var arc = new MenuItem { Header = "Add arc point" };
        arc.Click += (_, _) => GeometryEdgeArc(page.X, page.Y);
        menu.Items.Add(add);
        menu.Items.Add(arc);
        menu.PlacementTarget = this;
        menu.Placement = PlacementMode.MousePoint;
        menu.IsOpen = true;
        e.Handled = true;
    }

    private bool HitContextEdge(double x, double y, out GeometrySection? section, out int edge, out GeometryPoint point)
    {
        section = null;
        edge = -1;
        point = default;
        if (!EdgeFinite(x, y) || HitEdgeVertex(x, y))
            return false;

        var scale = EdgeViewScale();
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

        if (found is null || best > EdgeContextEdgeHit)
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
            if (!TryEdgeProject(x, y, start, end, out var t, out var projected))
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

    private bool HitEdgeVertex(double x, double y)
    {
        var best = double.PositiveInfinity;
        foreach (var candidate in Sections)
        {
            foreach (var vertex in candidate.Points)
            {
                var dx = vertex.X - x;
                var dy = vertex.Y - y;
                var distance = Math.Sqrt((dx * dx) + (dy * dy)) * EdgeViewScale();
                if (distance < best)
                    best = distance;
            }
        }

        return double.IsFinite(best) && best <= EdgeContextVertexHit;
    }

    private double EdgeViewScale()
    {
        ReadCalibrateView(out var scale, out _, out _);
        if (scale <= 0 || !double.IsFinite(scale))
            return 1;

        return scale;
    }

    private static bool TryEdgeProject(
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

    private static void InsertArcPoint(GeometrySection section, int edge, GeometryPoint point)
    {
        var flags = new List<bool>();
        var edges = section.Points.Count - 1;
        for (var i = 0; i < edges; i++)
        {
            if (i == edge)
            {
                flags.Add(true);
                flags.Add(true);
                continue;
            }

            flags.Add(i < section.EdgeFlags.Count && section.EdgeFlags[i]);
        }

        section.Points.Insert(edge + 1, point);
        section.EdgeFlags.Clear();
        section.EdgeFlags.AddRange(flags);
    }

    private static GeometryPoint ArcThrough(GeometryPoint start, GeometryPoint end, GeometryPoint onChord)
    {
        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        var length = Math.Sqrt((dx * dx) + (dy * dy));
        if (length == 0 || !double.IsFinite(length))
            return onChord;

        // Page Y grows downward, so clockwise of the chord is (-dy, dx).
        // A hit on the open chord is set off that side by a quarter of the chord.
        var quarter = length / 4;
        return new GeometryPoint(
            onChord.X + ((-dy / length) * quarter),
            onChord.Y + ((dx / length) * quarter));
    }

    private bool CommitEdgeSection(GeometrySection section, GeometrySection snapshot)
    {
        var store = JobGeometryStore();
        if (store is null)
            return false;

        var rate = FeetPerPaperInch(section.PageId);
        double? scale = rate == 0 ? null : rate;
        GeometryInstance? instance = null;
        try
        {
            instance = InstanceForEdge(store, snapshot);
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
                DropEdgeRow(store, instance.Id, section);

            return false;
        }
    }

    private static void DropEdgeRow(GeometryStore store, string instanceId, GeometrySection section)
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

    private static GeometryInstance? InstanceForEdge(GeometryStore store, GeometrySection section)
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

    private static GeometrySection CopyEdgeSection(GeometrySection section)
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

    private static void CopyEdgeOnto(GeometrySection target, GeometrySection source)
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

    private static bool EdgeFinite(double x, double y)
    {
        return double.IsFinite(x) && double.IsFinite(y);
    }
}
