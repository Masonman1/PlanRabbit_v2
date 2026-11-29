using Workbench.Domain;

namespace Workbench.Editor;

internal static class InstancePrimitives
{
    internal static double Value(string name)
    {
        return Value(name, FormDialog.Open()?.Instance);
    }

    internal static double Value(string name, GeometryInstance? instance)
    {
        if (instance is null)
            return 0;

        if (string.Equals(name, "!LinearTotal", StringComparison.Ordinal))
        {
            var sum = 0.0;
            foreach (var section in instance.Sections)
                sum += section.Length;

            return sum;
        }

        if (string.Equals(name, "!PointCount", StringComparison.Ordinal))
        {
            var count = 0;
            foreach (var section in instance.Sections)
                count += section.Points.Count;

            return count;
        }

        if (string.Equals(name, "!SegmentCount", StringComparison.Ordinal))
            return instance.Sections.Count;

        return 0;
    }
}
