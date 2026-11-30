using System.Windows;
using System.Windows.Threading;
using Workbench.Data;

namespace Workbench.Editor;

public partial class MainWindow
{
    private void PageTreeSelected(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (_pageTreeFilling || _pageTreeHoldOpen)
            return;

        if (e.NewValue is not PageTreeNode node)
            return;

        if (node.Kind is PageTreeKind.Overlay or PageTreeKind.Instance)
        {
            SelectOnly(node);
            return;
        }

        OpenClicked(node);
    }

    private void OpenClicked(PageTreeNode node)
    {
        if (node.Kind == PageTreeKind.Folder || node.IsPending || string.IsNullOrEmpty(node.Id))
            return;

        var tab = SelectedSheetTab();
        if (tab is not null && tab.PageId == node.Id && tab.Frame is not null)
        {
            LastPage.SetShown(this, node.Id);
            SyncShownHighlight(node.Id);
            return;
        }

        LastPage.SetShown(this, node.Id);
        SyncShownHighlight(node.Id);
        OpenListed(node);
        ReloadInstanceLists();
    }

    private void SelectShownPage(string shownId)
    {
        if (PageTree.ItemsSource is not IEnumerable<PageTreeNode> roots)
            return;

        if (PageTree.SelectedItem is not null)
            return;

        var node = FindPage(roots, shownId);
        if (node is null)
            return;

        _pageTreeFilling = true;
        SelectPageNode(node);
        _pageTreeFilling = false;
    }

    private void OpenListed(PageTreeNode page)
    {
        var folder = JobStore.FolderOf(OpenJob.HeldFolder());
        var fullPath = JobStore.JobFileFor(folder, page.FilePath);
        var place = SheetPlace(page.Id, fullPath);
        if (place is null)
            return;

        ShowPageOnActiveTab(page.Id, page.Name, fullPath, place);
    }
}
