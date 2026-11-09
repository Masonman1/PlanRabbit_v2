using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private static void FlagSplit(GeometrySection section, int edge, GeometryPoint point, bool flag)
    {
        var flags = new List<bool>();
        var edges = section.Points.Count - 1;
        for (var i = 0; i < edges; i++)
        {
            if (i == edge)
            {
                flags.Add(flag);
                flags.Add(flag);
                continue;
            }

            flags.Add(i < section.EdgeFlags.Count && section.EdgeFlags[i]);
        }

        section.Points.Insert(edge + 1, point);
        section.EdgeFlags.Clear();
        section.EdgeFlags.AddRange(flags);
    }
}
