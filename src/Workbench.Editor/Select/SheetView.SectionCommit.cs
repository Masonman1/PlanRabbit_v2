using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private static void SectionCommit(
        GeometryStore store,
        GeometryInstance instance,
        GeometrySection snapshot,
        double? scale,
        params GeometrySection[] replacements)
    {
        // Write the replacement before deleting the old row so the last section keeps its instance.
        foreach (var replacement in replacements)
            store.WriteSection(instance, replacement, scale);

        store.DeleteSection(instance.Id, snapshot);
    }
}
