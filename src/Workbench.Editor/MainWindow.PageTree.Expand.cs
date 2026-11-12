using System.Windows;
using System.Windows.Controls;

namespace Workbench.Editor;

public partial class MainWindow
{
    private void ExpandFoldersClick(object sender, RoutedEventArgs e)
    {
        _openTabWriteLock++;
        try
        {
            PageTree.UpdateLayout();
            ExpandAll(PageTree);
        }
        finally
        {
            _openTabWriteLock--;
        }

        SaveOpenTabs();
    }

    private void CollapseFoldersClick(object sender, RoutedEventArgs e)
    {
        _openTabWriteLock++;
        try
        {
            PageTree.UpdateLayout();
            CollapseAll(PageTree);
        }
        finally
        {
            _openTabWriteLock--;
        }

        SaveOpenTabs();
    }

    private static void ExpandAll(ItemsControl parent)
    {
        parent.UpdateLayout();
        foreach (var item in parent.Items)
        {
            if (item is not PageTreeNode node || node.Kind != PageTreeKind.Folder)
                continue;

            if (parent.ItemContainerGenerator.ContainerFromItem(item) is not TreeViewItem container)
                continue;

            container.IsExpanded = true;
            container.UpdateLayout();
            ExpandAll(container);
        }
    }

    private static void CollapseAll(ItemsControl parent)
    {
        parent.UpdateLayout();
        foreach (var item in parent.Items)
        {
            if (item is not PageTreeNode node || node.Kind != PageTreeKind.Folder)
                continue;

            if (parent.ItemContainerGenerator.ContainerFromItem(item) is not TreeViewItem container)
                continue;

            if (container.IsExpanded)
                CollapseAll(container);

            container.IsExpanded = false;
        }
    }
}
