using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private static void SectionCopy(GeometrySection target, GeometrySection source)
    {
        target.Id = source.Id;
        target.InstanceId = source.InstanceId;
        target.PageId = source.PageId;
        target.Length = source.Length;
        target.Closed = source.Closed;
        target.Points.Clear();
        foreach (var point in source.Points)
            target.Points.Add(point);
        target.EdgeFlags.Clear();
        foreach (var flag in source.EdgeFlags)
            target.EdgeFlags.Add(flag);
    }
}
