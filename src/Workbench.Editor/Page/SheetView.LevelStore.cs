using System.Windows;
using Workbench.Data;

namespace Workbench.Editor;

public partial class SheetView
{
    private void CommitLevel(double degrees)
    {
        var pageId = _levelPageId;
        CancelLevel();
        if (pageId.Length == 0)
            return;

        double stored;
        try
        {
            stored = new PageStore().LevelFor(JobStore.FolderOf(OpenJob.HeldFolder()), pageId, degrees);
        }
        catch (Exception error)
        {
            MessageBox.Show(HostWindow(), error.Message, "Level", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var window = HostWindow();
        if (window is null)
        {
            ShowPageLevel(stored);
            return;
        }

        window.ShowStoredLevel(pageId, stored);
    }
}
