using System.IO;
using System.Windows;
using Microsoft.Data.Sqlite;
using Workbench.Data;

namespace Workbench.Editor;

public static class DeletePage
{
    public static bool CanDelete(string? folder)
    {
        if (!OpenJob.IsOpen(folder))
            return false;

        var window = Host();
        if (!RenameIsClosed(window))
            return false;

        if (window is MainWindow main && main.MarkedPages().Count > 0)
            return true;

        return !string.IsNullOrEmpty(CurrentPage(window, folder ?? ""));
    }

    public static void Run(Window window, string? folder)
    {
        if (window is null || !OpenJob.IsOpen(folder) || !RenameIsClosed(window))
            return;

        var open = folder ?? "";
        var pages = Targets(window, open);
        if (pages.Count == 0)
            return;

        var deleteTiff = ConfirmTiff(window);
        if (deleteTiff is null)
            return;

        var kept = CurrentPage(window, open);
        var failed = DeleteEach(pages, deleteTiff.Value, open);
        if (failed is not null)
        {
            MessageBox.Show(
                window,
                failed,
                "Delete Page",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }

        ShowCurrent(window, kept, open);
    }

    private static MainWindow? Host()
    {
        var application = Application.Current;
        if (application is null)
            return null;

        if (application.MainWindow is MainWindow main)
            return main;

        foreach (Window open in application.Windows)
        {
            if (open is MainWindow found)
                return found;
        }

        return null;
    }

    private static bool RenameIsClosed(Window? window)
    {
        if (RenamePages.IsOpen)
            return false;

        if (window is MainWindow main)
            return main.PageRenameIsClosed();

        return true;
    }

    private static List<ChosenPage> Targets(Window window, string folder)
    {
        var pages = new List<ChosenPage>();
        if (window is MainWindow main)
        {
            foreach (var node in main.MarkedPages())
                pages.Add(new ChosenPage(node.Id, node.Name ?? ""));
        }

        if (pages.Count > 0)
            return pages;

        var shown = CurrentPage(window, folder);
        if (string.IsNullOrEmpty(shown))
            return pages;

        var name = window is MainWindow host ? host.PageTitle(shown) : "";
        pages.Add(new ChosenPage(shown, name));
        return pages;
    }

    private static string? DeleteEach(List<ChosenPage> pages, bool deleteTiff, string folder)
    {
        foreach (var page in pages)
        {
            try
            {
                var filePath = new PageStore().DeleteFor(folder, page.Id);
                if (deleteTiff)
                    RemoveTiffUnderPages(folder, filePath);
            }
            catch (Exception error)
            {
                return Failed(page, error);
            }
        }

        return null;
    }

    private static string Failed(ChosenPage page, Exception error)
    {
        var who = (page.Name ?? "").Trim();
        if (who.Length == 0)
            who = page.Id;

        return who + " was not deleted. " + error.Message;
    }

    private static bool? ConfirmTiff(Window window)
    {
        var answer = MessageBox.Show(
            window,
            "Delete the TIFF under pages?",
            "Delete Page",
            MessageBoxButton.YesNoCancel,
            MessageBoxImage.Question);
        if (answer == MessageBoxResult.Yes)
            return true;

        if (answer == MessageBoxResult.No)
            return false;

        return null;
    }

    private static void ShowCurrent(Window window, string keptPageId, string folder)
    {
        if (!OpenJob.IsOpen(folder))
        {
            LastPage.ClearShown(window, "");
            return;
        }

        try
        {
            using var held = JobSqlite.Open(folder, SqliteOpenMode.ReadOnly);
            var header = new JobStore().ReadHeader(folder, held);
            if (PageRemains(keptPageId, folder) && window is MainWindow main)
            {
                window.Title = LastPage.Title(header.Number, header.Name);
                LastPage.SetShown(window, keptPageId);
                main.LoadPagePane(keptPageId);
                return;
            }

            var pageId = LastPage.ShownPage(folder, null);
            LastPage.Show(window, header.Number, header.Name, pageId);
            if (string.IsNullOrEmpty(pageId) && window is MainWindow host)
                host.ClearShownPage();
        }
        catch (Exception error)
        {
            MessageBox.Show(
                window,
                error.Message,
                "Delete Page",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private static string CurrentPage(Window? window, string folder)
    {
        var pageId = window is MainWindow main ? main.ShownTabPageId() : "";
        return LastPage.ShownPage(folder, pageId);
    }

    private static bool PageRemains(string pageId, string folder)
    {
        if (string.IsNullOrEmpty(pageId))
            return false;

        if (folder.Length == 0)
            throw new InvalidOperationException("A job is not open.");

        using var held = JobSqlite.Open(folder, SqliteOpenMode.ReadOnly);
        foreach (var id in new JobStore().PageIds(held))
        {
            if (id == pageId)
                return true;
        }

        return false;
    }

    private static void RemoveTiffUnderPages(string jobFolder, string filePath)
    {
        if (!TryTiffUnderPages(jobFolder, filePath, out var fullPath))
            return;

        if (File.Exists(fullPath))
            File.Delete(fullPath);

        Ingest.RemoveRawPalettes(new[] { fullPath });
    }

    private static bool TryTiffUnderPages(string jobFolder, string filePath, out string fullPath)
    {
        fullPath = "";
        if (string.IsNullOrWhiteSpace(jobFolder) || string.IsNullOrWhiteSpace(filePath))
            return false;

        try
        {
            var pagesRoot = Path.GetFullPath(Path.Combine(jobFolder, "pages"));
            var candidate = Path.IsPathRooted(filePath)
                ? Path.GetFullPath(filePath)
                : Path.GetFullPath(Path.Combine(jobFolder, filePath));
            if (!JobStore.IsUnder(candidate, pagesRoot))
                return false;

            var extension = Path.GetExtension(candidate);
            if (!extension.Equals(".tif", StringComparison.OrdinalIgnoreCase)
                && !extension.Equals(".tiff", StringComparison.OrdinalIgnoreCase))
                return false;

            if (Directory.Exists(candidate))
                return false;

            fullPath = candidate;
            return true;
        }
        catch (Exception error) when (error is ArgumentException or NotSupportedException or PathTooLongException or IOException)
        {
            return false;
        }
    }

    private readonly record struct ChosenPage(string Id, string Name);
}
