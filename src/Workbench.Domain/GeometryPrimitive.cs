namespace Workbench.Domain;

public static class GeometryPrimitive
{
    public const string LinearTotal = "!LinearTotal";

    public const string PointCount = "!PointCount";

    public const string SegmentCount = "!SegmentCount";

    public readonly struct Target
    {
        private readonly int _kind;

        private Target(int kind, GeometryInstance? geometry)
        {
            _kind = kind;
            Geometry = geometry;
        }

        public GeometryInstance? Geometry { get; }

        public static Target Empty { get; } = new(0, null);

        public static Target Catalog { get; } = new(1, null);

        public static Target Item { get; } = new(2, null);

        public static Target Instance(GeometryInstance geometry)
        {
            return new Target(3, geometry);
        }

        internal bool ReadsInstance => _kind == 3 && Geometry is not null;
    }

    public readonly record struct Amounts(double LinearTotal, double PointCount, double SegmentCount)
    {
        public double For(string label)
        {
            if (string.Equals(label, GeometryPrimitive.LinearTotal, StringComparison.Ordinal))
                return LinearTotal;

            if (string.Equals(label, GeometryPrimitive.PointCount, StringComparison.Ordinal))
                return PointCount;

            if (string.Equals(label, GeometryPrimitive.SegmentCount, StringComparison.Ordinal))
                return SegmentCount;

            return 0;
        }
    }

    public static bool Is(string? label)
    {
        return string.Equals(label, LinearTotal, StringComparison.Ordinal)
            || string.Equals(label, PointCount, StringComparison.Ordinal)
            || string.Equals(label, SegmentCount, StringComparison.Ordinal);
    }

    public static Amounts Evaluate(Target target)
    {
        if (!target.ReadsInstance || target.Geometry is null)
            return new Amounts(0, 0, 0);

        var length = 0.0;
        var points = 0;
        foreach (var section in target.Geometry.Sections)
        {
            length += section.Length;
            points += section.Points.Count;
        }

        return new Amounts(length, points, target.Geometry.Sections.Count);
    }

    public static double Value(Target target, string label)
    {
        return Evaluate(target).For(label);
    }
}
