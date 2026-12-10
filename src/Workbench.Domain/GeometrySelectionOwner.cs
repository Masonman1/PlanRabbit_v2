namespace Workbench.Domain;

public sealed class GeometrySelectionOwner
{
    public GeometrySelectionFact Current { get; set; } = GeometrySelectionFact.Empty;
}
