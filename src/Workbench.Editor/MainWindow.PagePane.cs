using System.IO;
using System.Windows.Controls;
using Workbench.Data;

namespace Workbench.Editor;

public partial class MainWindow
{
    private bool _pagePaneFilling;

    private string _pagePanePlace = "";

    public void LoadPagePane()
    {
        var pages = ReadPages();
        var selected = -1;
        for (var i = 0; i < pages.Count; i++)
        {
            if (pages[i].Id == LastPage.ShownPageId)
            {
                selected = i;
                break;
            }
        }

        _pagePaneFilling = true;
        PagePane.ItemsSource = pages;
        PagePane.SelectedIndex = selected;
        _pagePaneFilling = false;
        if (selected >= 0)
            OpenListed(pages[selected]);

        ReloadInstanceLists();
    }

    public void ClearPagePane()
    {
        _pagePaneFilling = true;
        PagePane.ItemsSource = null;
        PagePane.SelectedIndex = -1;
        _pagePaneFilling = false;
        _pagePanePlace = "";
        ReloadInstanceLists();
    }

    public void ShowRenamedTitle(PageRenameRow renamed)
    {
        if (renamed is null || string.IsNullOrEmpty(renamed.Id))
            return;

        if (PagePane.ItemsSource is not IEnumerable<PageRenameRow> pages)
            return;

        var found = false;
        foreach (var page in pages)
        {
            if (page.Id != renamed.Id)
                continue;

            page.Title = renamed.Title ?? "";
            page.FilePath = renamed.FilePath ?? "";
            found = true;
            break;
        }

        if (!found)
            return;

        var selected = PagePane.SelectedItem;
        _pagePaneFilling = true;
        PagePane.ItemsSource = pages.ToList();
        PagePane.SelectedItem = selected;
        _pagePaneFilling = false;
    }

    private void PagePaneSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_pagePaneFilling)
            return;

        if (PagePane.SelectedItem is not PageRenameRow page)
            return;

        LastPage.SetShown(page.Id);
        OpenListed(page);
        ReloadInstanceLists();
    }

    private void OpenListed(PageRenameRow page)
    {
        var fullPath = TiffPath(page.FilePath);
        var place = FrameCache.Place(page.Id, fullPath);
        if (place is null || place == _pagePanePlace)
            return;

        _pagePanePlace = place;
        Sheet.OpenPage(page.Id, fullPath);
    }

    private static List<PageRenameRow> ReadPages()
    {
        if (!JobStore.IsOpen)
            return new List<PageRenameRow>();

        try
        {
            return new PageStore().List()
                .OrderBy(page => page.SortOrder)
                .ThenBy(page => page.Id, StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception)
        {
            return new List<PageRenameRow>();
        }
    }

    private static string TiffPath(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return "";

        var folder = JobStore.OpenFolder;
        if (string.IsNullOrWhiteSpace(folder))
            return "";

        try
        {
            return Path.IsPathRooted(filePath)
                ? Path.GetFullPath(filePath)
                : Path.GetFullPath(Path.Combine(folder, filePath));
        }
        catch (Exception error) when (error is ArgumentException
            or NotSupportedException
            or PathTooLongException
            or IOException)
        {
            return "";
        }
    }
}
