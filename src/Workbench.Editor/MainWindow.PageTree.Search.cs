using System.Windows;
using System.Windows.Controls;

namespace Workbench.Editor;

public partial class MainWindow
{
    private string _pageTreeQuery = "";

    private void PageTreeSearchChanged(object sender, TextChangedEventArgs e)
    {
        _pageTreeQuery = PageTreeSearch.Text ?? "";
        ApplyPageTreeQuery();
    }

    private void PageTreeSearchClear(object sender, RoutedEventArgs e)
    {
        PageTreeSearch.Text = "";
    }

    private void ApplyPageTreeQuery()
    {
        if (PageTree.ItemsSource is not IEnumerable<PageTreeNode> roots)
            return;

        var filling = _pageTreeFilling;
        _pageTreeFilling = true;
        try
        {
            foreach (var node in roots)
                ApplyPageTreeQuery(node);
        }
        finally
        {
            _pageTreeFilling = filling;
        }
    }

    private bool ApplyPageTreeQuery(PageTreeNode node)
    {
        var descendant = false;
        foreach (var child in node.Children)
        {
            if (ApplyPageTreeQuery(child))
                descendant = true;
        }

        var shown = _pageTreeQuery.Length == 0
            || node.Name.Contains(_pageTreeQuery, StringComparison.OrdinalIgnoreCase)
            || descendant;
        node.SearchShown = shown;
        return shown;
    }
}
