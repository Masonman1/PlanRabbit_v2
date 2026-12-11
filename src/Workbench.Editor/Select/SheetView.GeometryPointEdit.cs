using System.Data.Common;
using System.IO;
using System.Windows;
using System.Windows.Input;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public bool GeometryPointEdit(double x, double y)
    {
        if (!HitDragVertex(x, y, out var section, out var point) || section is null)
            return false;

        var index = section.PointIndex(point);
        if (index < 0)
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
            if (!SectionCommit(snapshot, section))
            {
                CopyEditOnto(section, snapshot);
                return false;
            }
        }

        InvalidateOverlay();
        if (Window.GetWindow(this) is MainWindow host)
            host.RefreshInstanceLists();
        return true;
    }

    private bool HitEditVertex(double x, double y, out GeometrySection? section, out GeometryPoint point)
    {
        return HitDragVertex(x, y, out section, out point);
    }

    private static void RemoveEditedPoint(GeometrySection section, int index)
    {
        var flags = new List<GeometryEdgeFlag>();
        var edges = section.Points.Count - 1;
        var sectionId = section.Points.Count == 0 ? 0 : section.Points[0].SectionId;
        for (var i = 0; i < edges; i++)
        {
            if (i == index - 1 || i == index)
                continue;

            var ordinal = section.Points[i].Ordinal;
            flags.Add(new GeometryEdgeFlag(sectionId, flags.Count, GeometryLength.FlagAt(section.EdgeFlags, ordinal)));
        }

        if (index > 0 && index < section.Points.Count - 1)
            flags.Insert(index - 1, new GeometryEdgeFlag(sectionId, 0, false));

        section.Points.RemoveAt(index);
        section.EdgeFlags.Clear();
        section.EdgeFlags.AddRange(flags);
        section.Renumber();
    }

    private bool DeleteEditedSection(GeometrySection section)
    {
        if (section.Id <= 0 || section.InstanceId.Length == 0 || !PageStillStored(section.PageId))
            return false;

        var store = JobGeometryStore(_folder);
        if (store is null)
            return false;

        while (true)
        {
            try
            {
                store.DeleteSection(section);
                break;
            }
            catch (Exception error) when ((error is IOException or DbException) && ExternalFault.Is(error))
            {
                if (ExternalFault.Show(Window.GetWindow(this), error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return false;
            }
            catch (Exception error) when (error is IOException or DbException)
            {
                return false;
            }
        }

        var next = new List<GeometrySection>();
        foreach (var item in Sections)
        {
            if (!ReferenceEquals(item, section))
                next.Add(item);
        }

        Sections = next;
        SetSelection(SelectionMinus(section));
        return true;
    }

    private static GeometrySection CopyEditSection(GeometrySection section)
    {
        var copy = new GeometrySection();
        SectionCopy.Copy(copy, section);
        return copy;
    }

    private static void CopyEditOnto(GeometrySection target, GeometrySection source)
    {
        SectionCopy.Copy(target, source);
    }

}
