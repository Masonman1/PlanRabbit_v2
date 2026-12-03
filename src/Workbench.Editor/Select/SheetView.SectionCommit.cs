using System.Data.Common;
using System.IO;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private bool SectionCommit(GeometrySection snapshot, params GeometrySection[] replacements)
    {
        var store = JobGeometryStore(_folder);
        if (store is null)
            return false;

        var rate = FeetPerPaperInch(snapshot.PageId);
        double? scale = rate == 0 ? null : rate;
        GeometryInstance? instance = null;
        try
        {
            instance = InstanceForSection(store, snapshot);
            if (instance is null)
                return false;

            // Write the replacement before deleting the old row so the last section keeps its instance.
            foreach (var replacement in replacements)
                store.WriteSection(instance, replacement, scale);

            store.DeleteSection(instance.Id, snapshot);
            return true;
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            if (instance is not null)
            {
                for (var i = replacements.Length - 1; i >= 0; i--)
                    SectionDrop(store, instance.Id, replacements[i]);
            }

            return false;
        }
    }
}
