namespace Workbench.Domain;

public class GeometryDraft
{
    public List<GeometryPoint> Points { get; } = new();

    public GeometryPoint? RubberBandEnd { get; set; }

    public void Append(GeometryPoint point)
    {
        Points.Add(new GeometryPoint(0, Points.Count, point.X, point.Y));
    }
}
