namespace Workbench.Domain;

public readonly record struct GeometryDraftFact(
    bool Open,
    IReadOnlyList<GeometryPoint> Points,
    string Kind,
    string InstanceId,
    string PageId)
{
    public static GeometryDraftFact Closed { get; } = new(
        false,
        Array.Empty<GeometryPoint>(),
        "",
        "",
        "");
}
