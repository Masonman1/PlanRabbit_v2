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
            var copy = new GeometrySection();
            SectionCopy.Copy(copy, section);
            copy.PageId = pageId ?? "";
            for (var i = 0; i < copy.Points.Count; i++)
            {
                var point = copy.Points[i];
                copy.Points[i] = point with { X = point.X + dx, Y = point.Y + dy };
            }

            placed.Add(copy);
        }

        return placed;
    }
}
