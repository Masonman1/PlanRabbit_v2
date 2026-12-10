using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private void AddBoxCorners(GeometrySection section)
    {
        WriteBox(section, DraftPoints[0], DraftPoints[1]);
    }

    private void AddArcEdgeFlags(GeometrySection section)
    {
        var edges = section.Points.Count - 1;
        if (edges < 1 || _arcEnds.Count == 0)
            return;

        var flags = new bool[edges];
        var curved = false;
        foreach (var end in _arcEnds)
        {
            if (end < 2 || end >= section.Points.Count)
                continue;

            flags[end - 2] = true;
            flags[end - 1] = true;
            curved = true;
        }

        if (!curved)
            return;

        for (var i = 0; i < edges; i++)
            section.EdgeFlags.Add(new GeometryEdgeFlag(0, i, flags[i]));
    }
}
