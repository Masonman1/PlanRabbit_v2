namespace Workbench.Domain;

public readonly record struct GeometryPoint(long SectionId, int Ordinal, double X, double Y)
{
    public bool Equals(GeometryPoint other)
    {
        return X.Equals(other.X) && Y.Equals(other.Y);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(X, Y);
    }

    public bool SameKey(GeometryPoint other)
    {
        return SectionId == other.SectionId && Ordinal == other.Ordinal;
    }
}

public readonly record struct GeometryEdgeFlag(long SectionId, int Ordinal, bool Flag);

public class GeometrySection
{
    public long Id { get; set; }

    public string InstanceId { get; set; } = "";

    public string PageId { get; set; } = "";

    public List<GeometryPoint> Points { get; } = new();

    public List<GeometryEdgeFlag> EdgeFlags { get; } = new();

    public double Length { get; set; }

    public bool Closed { get; set; }

    public int PointIndex(GeometryPoint point)
    {
        for (var i = 0; i < Points.Count; i++)
        {
            if (Points[i].SameKey(point))
                return i;
        }

        return -1;
    }

    public void Renumber()
    {
        for (var i = 0; i < Points.Count; i++)
            Points[i] = Points[i] with { Ordinal = i };

        for (var i = 0; i < EdgeFlags.Count; i++)
            EdgeFlags[i] = EdgeFlags[i] with { Ordinal = i };
    }
}
