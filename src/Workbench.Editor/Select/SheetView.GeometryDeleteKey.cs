using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public void GeometryDeleteKey()
    {
        if (Selection.Count == 0)
            return;

        var instances = _geometryStore.LoadJob();
        foreach (var section in Selection)
            _geometryStore.DeleteSection(InstanceIdFor(instances, section), section);

        Selection.Clear();
    }

    private static string InstanceIdFor(IReadOnlyList<GeometryInstance> instances, GeometrySection section)
    {
        foreach (var instance in instances)
        {
            foreach (var stored in instance.Sections)
            {
                if (SameStoredSection(stored, section))
                    return instance.Id;
            }
        }

        return "";
    }

    private static bool SameStoredSection(GeometrySection stored, GeometrySection section)
    {
        if (stored.PageId != section.PageId || stored.Length != section.Length)
            return false;
        if (stored.Points.Count != section.Points.Count || stored.EdgeFlags.Count != section.EdgeFlags.Count)
            return false;

        for (var i = 0; i < stored.Points.Count; i++)
        {
            if (stored.Points[i].X != section.Points[i].X || stored.Points[i].Y != section.Points[i].Y)
                return false;
        }

        for (var i = 0; i < stored.EdgeFlags.Count; i++)
        {
            if (stored.EdgeFlags[i] != section.EdgeFlags[i])
                return false;
        }

        return true;
    }
}
