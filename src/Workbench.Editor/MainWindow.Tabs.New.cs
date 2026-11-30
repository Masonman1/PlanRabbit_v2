using System.Windows;
using Workbench.Data;

namespace Workbench.Editor;

public partial class MainWindow
{
    private void NewTabClick(object sender, RoutedEventArgs e)
    {
        NewEmptyTab();
    }

    internal void NewEmptyTab()
    {
        var tab = AddEmptyTab();
        tab.Title.Text = "empty";
        tab.PageId = "";
        tab.Place = "";
        tab.Frame = null;
        LastPage.SetShown(this, "");
        StampSheetPlaces();
        ReloadInstanceLists();
    }

    internal void OpenPageInNewTab(PageTreeNode node)
    {
        if (node is null || node.Kind == PageTreeKind.Folder || node.IsPending || string.IsNullOrEmpty(node.Id))
            return;

        var folder = JobStore.FolderOf(OpenJob.HeldFolder());
        var fullPath = JobStore.JobFileFor(folder, node.FilePath);
        var place = SheetPlace(node.Id, fullPath);
        if (place is null)
            return;

        var tab = AddEmptyTab();
        LoadSheetFrame(tab, node.Id, node.Name, fullPath, place);
    }
}
