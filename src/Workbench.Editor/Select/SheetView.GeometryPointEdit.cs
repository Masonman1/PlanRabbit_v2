using System.Data.Common;
using System.IO;
using System.Windows;
using System.Windows.Input;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private bool _pointEditHooked;

    public bool GeometryPointEdit(double x, double y)
    {
        if (ArmedToolId.Length > 0)
            return false;

        if (!HitDragVertex(x, y, out var section, out var index) || section is null)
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
        return HitDragVertex(x, y, out section, out index);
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

            SectionCommit(store, instance, snapshot, scale, section);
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
        SectionDrop(store, instanceId, section);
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
        var copy = new GeometrySection();
        SectionCopy(copy, section);
        return copy;
    }

    private static void CopyEditOnto(GeometrySection target, GeometrySection source)
    {
        SectionCopy(target, source);
    }

}
