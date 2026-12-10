namespace Workbench.Domain;

public readonly record struct GeometrySnapResult(bool Hit, double PageX, double PageY);

public readonly record struct GeometryPointerFact(double ViewX, double ViewY, GeometrySnapResult Snap);
