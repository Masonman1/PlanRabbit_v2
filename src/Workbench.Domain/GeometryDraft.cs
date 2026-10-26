namespace Workbench.Domain;

public class GeometryDraft
{
    public List<GeometryPoint> Points { get; } = new();

    public GeometryPoint? RubberBandEnd { get; set; }
}
