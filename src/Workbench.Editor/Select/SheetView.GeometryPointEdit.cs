using System.Data.Common;
using System.IO;
using System.Windows;
using System.Windows.Input;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private const double PointEditHit = 10;

    private bool _pointEditHooked;

    public bool GeometryPointEdit(double x, double y)
    {
        if (ArmedToolId.Length > 0)
            return false;

        if (!HitEditVertex(x, y, out var section, out var index) || section is null)
            return false;

        if (section.Points.Count < 3)
        {
            if (!DeleteEditedSection(section))
                return false;
        }
        else
        {
            var snapshot = CopyEditSection(section);
            RemoveEditedPoint(section, index);
            if (!CommitEditSection(section, snapshot))
            {
                CopyEditOnto(section, snapshot);
                return false;
            }
        }

        _pageStroke?.InvalidateVisual();
        if (Window.GetWindow(this) is MainWindow host)
            host.RefreshInstanceLists();
        return true;
    }

    private void ArmPointEdit()
    {
        if (_pointEditHooked)
            return;

        _pointEditHooked = true;
        PreviewMouseLeftButtonDown += OnPointEditMouse;
        ArmPointInsert();
    }

    private void OnPointEditMouse(object sender, MouseButtonEventArgs e)
    {
        if (e.Handled || e.ChangedButton != MouseButton.Left || e.ClickCount < 2)
            return;

        if (ArmedToolId.Length > 0)
            return;

        var view = e.GetPosition(this);
        if (_calibrating || OnLegendOverlay(view))
            return;

        var page = ViewToPage(view);
        if (!GeometryPointEdit(page.X, page.Y))
            return;

        e.Handled = true;
    }

    private bool HitEditVertex(double x, double y, out GeometrySection? section, out int index)
    {
        section = null;
        index = -1;
        if (!EditFinite(x, y))
            return false;

        var best = double.PositiveInfinity;
        GeometrySection? found = null;
        var foundIndex = -1;
        foreach (var candidate in Sections)
        {
            for (var i = 0; i < candidate.Points.Count; i++)
            {
                var distance = EditViewPixels(x, y, candidate.Points[i].X, candidate.Points[i].Y);
                if (distance >= best)
                    continue;

                best = distance;
                found = candidate;
                foundIndex = i;
            }
        }

        if (found is null || best > PointEditHit)
            return false;

        section = found;
        index = foundIndex;
        return true;
    }

    private double EditViewPixels(double x0, double y0, double x1, double y1)
    {
        var dx = x1 - x0;
        var dy = y1 - y0;
        var distance = Math.Sqrt((dx * dx) + (dy * dy)) * EditViewScale();
        if (!double.IsFinite(distance))
            return double.PositiveInfinity;

        return distance;
    }

    private double EditViewScale()
    {
        ReadCalibrateView(out var scale, out _, out _);
        if (scale <= 0 || !double.IsFinite(scale))
            return 1;

        return scale;
    }

    private static void RemoveEditedPoint(GeometrySection section, int index)
    {
        var flags = new List<bool>();
        var edges = section.Points.Count - 1;
        for (var i = 0; i < edges; i++)
        {
            if (i == index - 1 || i == index)
                continue;

            flags.Add(i < section.EdgeFlags.Count && section.EdgeFlags[i]);
        }

        if (index > 0 && index < section.Points.Count - 1)
            flags.Insert(index - 1, false);

        section.Points.RemoveAt(index);
        section.EdgeFlags.Clear();
        section.EdgeFlags.AddRange(flags);
    }

    private bool DeleteEditedSection(GeometrySection section)
    {
        var store = JobGeometryStore();
        if (store is null)
            return false;

        try
        {
            var instance = InstanceForEdit(store, section);
            if (instance is null)
                return false;

            store.DeleteSection(instance.Id, section);
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            return false;
        }

        var next = new List<GeometrySection>();
        foreach (var item in Sections)
        {
            if (!ReferenceEquals(item, section))
                next.Add(item);
        }

        Sections = next;
        Selection.Remove(section);
        return true;
    }

    private bool CommitEditSection(GeometrySection section, GeometrySection snapshot)
    {
        var store = JobGeometryStore();
        if (store is null)
            return false;

        var rate = FeetPerPaperInch(section.PageId);
        double? scale = rate == 0 ? null : rate;
        GeometryInstance? instance = null;
        try
        {
            instance = InstanceForEdit(store, snapshot);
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
                DropEditRow(store, instance.Id, section);

            return false;
        }
    }

    private static void DropEditRow(GeometryStore store, string instanceId, GeometrySection section)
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

    private static GeometryInstance? InstanceForEdit(GeometryStore store, GeometrySection section)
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

    private static GeometrySection CopyEditSection(GeometrySection section)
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

    private static void CopyEditOnto(GeometrySection target, GeometrySection source)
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

    private static bool EditFinite(double x, double y)
    {
        return double.IsFinite(x) && double.IsFinite(y);
    }
}
