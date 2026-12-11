using System.IO;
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

        if (!PageStillStored(pageId))
            return;

        string? missing;
        try
        {
            missing = new PageStore().LevelFor(_folder, pageId, degrees);
        }
        catch (Exception error) when (error is IOException or System.Data.Common.DbException)
        {
            MessageBox.Show(HostWindow(), error.Message, "Level", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (missing is not null)
        {
            MessageBox.Show(HostWindow(), missing, "Level", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var stored = degrees;

        var window = HostWindow();
        if (window is null)
        {
            ShowPageLevel(stored);
            return;
        }

        window.ShowStoredLevel(pageId, stored);
    }
}
