using System.Windows;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private static bool TryStoredBox(GeometrySection section, out Rect rect)
    {
        rect = default;
        var points = section.Points;
        if (points.Count < 3)
            return false;

        var box = new GeometrySection();
        if (!WriteBox(box, points[0], points[2]))
            return false;

        if (points.Count != box.Points.Count || section.EdgeFlags.Count != box.EdgeFlags.Count)
            return false;

        for (var i = 0; i < box.Points.Count; i++)
        {
            if (points[i] != box.Points[i])
                return false;
        }

        var first = box.Points[0];
        var opposite = box.Points[2];
        rect = RectFromCorners(first.X, first.Y, opposite.X, opposite.Y);
        return true;
    }

    private static bool WriteBox(GeometrySection section, GeometryPoint first, GeometryPoint opposite)
    {
        if (first.X == opposite.X || first.Y == opposite.Y)
            return false;

        var sectionId = first.SectionId;
        section.Points.Clear();
        section.Points.Add(new GeometryPoint(sectionId, 0, first.X, first.Y));
        section.Points.Add(new GeometryPoint(sectionId, 1, opposite.X, first.Y));
        section.Points.Add(new GeometryPoint(sectionId, 2, opposite.X, opposite.Y));
        section.Points.Add(new GeometryPoint(sectionId, 3, first.X, opposite.Y));
        section.EdgeFlags.Clear();
        section.Closed = true;
        section.Renumber();
        return true;
    }

    private GeometryPoint BoxCorner(double x, double y)
    {
        return SnapWinner(x, y);
    }
}
