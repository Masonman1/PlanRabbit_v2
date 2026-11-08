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
        if (!HitContextEdge(page.X, page.Y, out _, out _, out _))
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
        if (HitEdgeVertex(x, y))
            return false;

        if (!TryNearestSection(x, y, out section) || section is null || _nearestEdge < 0)
            return false;

        edge = _nearestEdge;
        point = _nearestEdgePoint;
        return true;
    }

    private bool HitEdgeVertex(double x, double y)
    {
        return HitDragVertex(x, y, out _, out _);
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

}
