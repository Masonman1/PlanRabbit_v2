using System.IO;
using System.Windows;
using Workbench.Data;

namespace Workbench.Editor;

public static class DeletePage
{
    public static bool CanDelete(string? folder)
    {
        var window = Host();
        if (window is null || window.Session.Phase != JobSession.State.Open)
            return false;

        if (!RenameIsClosed(window))
            return false;

        if (window is MainWindow main && main.MarkedPages().Count > 0)
            return true;

        return !string.IsNullOrEmpty(CurrentPage(window, folder ?? ""));
    }

    public static void Run(Window window, string? folder)
    {
        if (window is not MainWindow main || main.Session.Phase != JobSession.State.Open || !RenameIsClosed(window))
            return;

        var open = folder ?? "";
        var pages = Targets(window, open);
        if (pages.Count == 0)
            return;

        var deleteTiff = ConfirmTiff(window);
        if (deleteTiff is null)
            return;

        var kept = CurrentPage(window, open);
        main.ClearSheetHolds();
        var failed = DeleteEach(window, pages, deleteTiff.Value, open);
        if (failed is not null)
        {
            MessageBox.Show(
                window,
                failed,
                "Delete Page",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }

        ShowCurrent(window, kept);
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

    private static string? DeleteEach(Window window, List<ChosenPage> pages, bool deleteTiff, string folder)
    {
        foreach (var page in pages)
        {
            while (true)
            {
                try
                {
                    var missing = new PageStore().DeleteFor(folder, page.Id, deleteTiff);
                    if (missing is not null)
                        return missing;

                    break;
                }
                catch (Exception error) when ((error is IOException
                    or UnauthorizedAccessException
                    or System.Data.Common.DbException) && ExternalFault.Is(error))
                {
                    if (ExternalFault.Show(window, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                        continue;

                    return null;
                }
                catch (Exception error) when (error is IOException
                    or UnauthorizedAccessException
                    or System.Data.Common.DbException)
                {
                    return Failed(page, error);
                }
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

    private static void ShowCurrent(Window window, string keptPageId)
    {
        if (window is not MainWindow main)
            return;

        var message = main.Session.ShowPage(main, keptPageId);
        if (message is null || ExternalFault.WasShown(message))
            return;

        MessageBox.Show(
            window,
            message,
            "Delete Page",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
    }

    private static string CurrentPage(Window? window, string folder)
    {
        var main = window as MainWindow;
        var pageId = main is null ? "" : main.ShownTabPageId();
        return LastPage.ShownPage(main?.Session, folder, pageId);
    }

    private readonly record struct ChosenPage(string Id, string Name);
}
