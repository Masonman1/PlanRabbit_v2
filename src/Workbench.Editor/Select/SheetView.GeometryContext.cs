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
    private bool _contextHooked;

    public bool GeometryBreak(double x, double y)
    {
        if (ArmedToolId.Length > 0)
            return false;

        if (!HitContextVertex(x, y, out var section, out var index) || section is null)
            return false;

        if (index <= 0 || index >= section.Points.Count - 1)
            return false;

        var snapshot = CopyContextSection(section);
        var piece1 = SliceContext(section, 0, index);
        var piece2 = SliceContext(section, index, section.Points.Count - 1);
        if (piece1.Points.Count < 2 || piece2.Points.Count < 2)
            return false;

        if (!CommitBreak(piece1, piece2, snapshot))
            return false;

        CopyContextOnto(section, piece1);
        var next = new List<GeometrySection>();
        foreach (var item in Sections)
        {
            next.Add(item);
            if (ReferenceEquals(item, section))
                next.Add(piece2);
        }

        Sections = next;
        if (!Selection.Contains(section))
            Selection.Add(section);

        _pageStroke?.InvalidateVisual();
        if (Window.GetWindow(this) is MainWindow host)
            host.RefreshInstanceLists();
        return true;
    }

    private bool CommitBreak(GeometrySection piece1, GeometrySection piece2, GeometrySection snapshot)
    {
        var store = JobGeometryStore();
        if (store is null)
            return false;

        var rate = FeetPerPaperInch(snapshot.PageId);
        double? scale = rate == 0 ? null : rate;
        GeometryInstance? instance = null;
        try
        {
            instance = InstanceForContext(store, snapshot);
            if (instance is null)
                return false;

            SectionCommit(store, instance, snapshot, scale, piece1, piece2);
            return true;
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            if (instance is not null)
            {
                DropBreakRow(store, instance.Id, piece2);
                DropBreakRow(store, instance.Id, piece1);
            }

            return false;
        }
    }

    private static void DropBreakRow(GeometryStore store, string instanceId, GeometrySection section)
    {
        SectionDrop(store, instanceId, section);
    }

    private void ArmVertexContext()
    {
        if (_contextHooked)
            return;

        _contextHooked = true;
        PreviewMouseRightButtonUp += OnVertexContextUp;
    }

    private void OnVertexContextUp(object sender, MouseButtonEventArgs e)
    {
        if (e.Handled || e.ChangedButton != MouseButton.Right)
            return;

        if (ArmedToolId.Length > 0)
            return;

        var page = ViewToPage(e.GetPosition(this));
        if (!HitContextVertex(page.X, page.Y, out _, out _))
            return;

        var menu = new ContextMenu();
        var delete = new MenuItem { Header = "Delete point" };
        delete.Click += (_, _) => GeometryPointEdit(page.X, page.Y);
        var split = new MenuItem { Header = "Break" };
        split.Click += (_, _) => GeometryBreak(page.X, page.Y);
        menu.Items.Add(delete);
        menu.Items.Add(split);
        menu.PlacementTarget = this;
        menu.Placement = PlacementMode.MousePoint;
        menu.IsOpen = true;
        e.Handled = true;
    }

    private bool HitContextVertex(double x, double y, out GeometrySection? section, out int index)
    {
        if (!HitDragVertex(x, y, out section, out index) || section is null || ContextThroughPoint(section, index))
        {
            section = null;
            index = -1;
            return false;
        }

        return true;
    }

    private static bool ContextThroughPoint(GeometrySection section, int index)
    {
        return index > 0
            && index < section.Points.Count - 1
            && index < section.EdgeFlags.Count
            && section.EdgeFlags[index - 1]
            && section.EdgeFlags[index];
    }

    private static GeometrySection SliceContext(GeometrySection source, int from, int to)
    {
        var piece = new GeometrySection
        {
            PageId = source.PageId
        };
        for (var i = from; i <= to; i++)
            piece.Points.Add(source.Points[i]);
        for (var i = from; i < to; i++)
            piece.EdgeFlags.Add(i < source.EdgeFlags.Count && source.EdgeFlags[i]);
        return piece;
    }

    private static GeometryInstance? InstanceForContext(GeometryStore store, GeometrySection section)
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

    private static GeometrySection CopyContextSection(GeometrySection section)
    {
        var copy = new GeometrySection();
        SectionCopy(copy, section);
        return copy;
    }

    private static void CopyContextOnto(GeometrySection target, GeometrySection source)
    {
        SectionCopy(target, source);
    }

}
