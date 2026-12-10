namespace Workbench.Domain;

public readonly record struct GeometrySelectionFact(string InstanceId, IReadOnlyList<long> SectionIds)
{
    public static GeometrySelectionFact Empty { get; } = new("", Array.Empty<long>());
}
