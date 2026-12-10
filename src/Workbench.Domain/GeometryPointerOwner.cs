namespace Workbench.Domain;

public sealed class GeometryPointerOwner
{
    public GeometryPointerFact Current { get; set; } = new(0, 0, new(false, 0, 0));
}
