using System.Data.Common;
using System.IO;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private bool SectionCommit(GeometrySection snapshot, params GeometrySection[] replacements)
    {
        if (snapshot.Id <= 0 || snapshot.InstanceId.Length == 0 || !PageStillStored(snapshot.PageId))
            return false;

        foreach (var replacement in replacements)
        {
            if (!PageStillStored(replacement.PageId))
                return false;
        }

        var store = JobGeometryStore(_folder);
        if (store is null)
            return false;

        var rate = FeetPerPaperInch(snapshot.PageId);
        double? scale = rate == 0 ? null : rate;
        var instance = new GeometryInstance { Id = snapshot.InstanceId };
        while (true)
        {
            try
            {
                // Write the replacement before deleting the old row so the last section keeps its instance.
                foreach (var replacement in replacements)
                    store.WriteSection(instance, replacement, scale);

                store.DeleteSection(snapshot);
                return true;
            }
            catch (Exception error) when ((error is IOException or DbException) && ExternalFault.Is(error))
            {
                var cause = error.Message ?? "";
                var choice = ExternalFault.Show(HostWindow(), cause, ExternalFault.Escape.Cancel);
                try
                {
                    for (var i = replacements.Length - 1; i >= 0; i--)
                    {
                        var replacement = replacements[i];
                        if (replacement.Id <= 0 || replacement.Id == snapshot.Id)
                            continue;

                        store.DeleteSection(replacement);
                    }
                }
                catch (Exception)
                {
                    ExternalFault.Show(HostWindow(), cause, ExternalFault.Escape.Cancel, false);
                    return false;
                }

                if (choice == ExternalFault.Choice.Retry)
                    continue;

                return false;
            }
            catch (Exception error) when (error is IOException or DbException)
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
}
