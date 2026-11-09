using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private static void SectionDrop(GeometryStore store, string instanceId, GeometrySection section)
    {
        store.DeleteSection(instanceId, section);
    }
}
