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

        if (snapshot.Id <= 0 || snapshot.InstanceId.Length == 0)
            return false;

        var rate = FeetPerPaperInch(snapshot.PageId);
        double? scale = rate == 0 ? null : rate;
        var instance = new GeometryInstance { Id = snapshot.InstanceId };
        try
        {
            // Write the replacement before deleting the old row so the last section keeps its instance.
            foreach (var replacement in replacements)
                store.WriteSection(instance, replacement, scale);

            store.DeleteSection(snapshot);
            return true;
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            for (var i = replacements.Length - 1; i >= 0; i--)
            {
                var replacement = replacements[i];
                if (replacement.Id <= 0 || replacement.Id == snapshot.Id)
                    continue;

                store.DeleteSection(replacement);
            }

            return false;
        }
    }
}
