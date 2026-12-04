using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private static void FlagSplit(GeometrySection section, int edge, GeometryPoint point, bool flag)
    {
        var flags = new List<GeometryEdgeFlag>();
        var edges = section.Points.Count - 1;
        var sectionId = section.Points.Count == 0 ? 0 : section.Points[0].SectionId;
        for (var i = 0; i < edges; i++)
        {
            if (i == edge)
            {
                flags.Add(new GeometryEdgeFlag(sectionId, flags.Count, flag));
                flags.Add(new GeometryEdgeFlag(sectionId, flags.Count, flag));
                continue;
            }

            var ordinal = section.Points[i].Ordinal;
            flags.Add(new GeometryEdgeFlag(
                sectionId,
                flags.Count,
                GeometryLength.FlagAt(section.EdgeFlags, ordinal)));
        }

        section.Points.Insert(edge + 1, new GeometryPoint(sectionId, 0, point.X, point.Y));
        section.EdgeFlags.Clear();
        section.EdgeFlags.AddRange(flags);
        section.Renumber();
    }
}
