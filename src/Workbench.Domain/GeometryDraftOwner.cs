namespace Workbench.Domain;

public sealed class GeometryDraftOwner
{
    public GeometryDraftFact Current { get; set; } = GeometryDraftFact.Closed;
}
