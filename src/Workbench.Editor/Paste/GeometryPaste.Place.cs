using Workbench.Domain;

namespace Workbench.Editor;

public sealed partial class GeometryPaste
{
    public List<GeometrySection> Place(GeometryPoint pointer, string pageId)
    {
        Translate(pointer, out var dx, out var dy);
        var placed = new List<GeometrySection>();
        foreach (var section in Sections)
        {
            var copy = new GeometrySection
            {
                PageId = pageId ?? "",
                Closed = section.Closed
            };
            foreach (var point in section.Points)
                copy.Points.Add(new GeometryPoint(point.X + dx, point.Y + dy));
            foreach (var flag in section.EdgeFlags)
                copy.EdgeFlags.Add(flag);

            placed.Add(copy);
        }

        return placed;
    }
}
