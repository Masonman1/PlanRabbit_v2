using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private readonly GeometryStore _geometryStore;

    public SheetView(GeometryStore geometryStore)
    {
        _geometryStore = geometryStore;
    }

    public IReadOnlyList<GeometrySection> Sections { get; private set; } = new List<GeometrySection>();
}
