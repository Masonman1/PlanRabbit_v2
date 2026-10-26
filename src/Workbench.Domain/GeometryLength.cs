namespace Workbench.Domain;

public static class GeometryLength
{
    private const double DotsPerInch = 200;

    public static double Feet(GeometrySection section, double feetPerPaperInch)
    {
        var points = section.Points;
        if (points.Count < 2)
            return 0;

        double paperInches = 0;
        var edges = points.Count - 1;
        for (var i = 0; i < edges; i++)
        {
            // A true edge flag marks an arc. Arc length is noted for later.
            if (i < section.EdgeFlags.Count && section.EdgeFlags[i])
                continue;

            var start = points[i];
            var end = points[i + 1];
            var dx = end.X - start.X;
            var dy = end.Y - start.Y;
            paperInches += Math.Sqrt((dx * dx) + (dy * dy)) / DotsPerInch;
        }

        return paperInches * feetPerPaperInch;
    }
}
