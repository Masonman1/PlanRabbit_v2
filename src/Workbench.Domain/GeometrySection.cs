namespace Workbench.Domain;

public readonly record struct GeometryPoint(double X, double Y);

public class GeometrySection
{
    public long Id { get; set; }

    public string InstanceId { get; set; } = "";

    public string PageId { get; set; } = "";

    public List<GeometryPoint> Points { get; } = new();

    public List<bool> EdgeFlags { get; } = new();

    public double Length { get; set; }

    public bool Closed { get; set; }
}
