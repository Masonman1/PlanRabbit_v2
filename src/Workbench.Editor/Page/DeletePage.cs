using System.IO;
using System.Windows;
using Workbench.Data;

namespace Workbench.Editor;

public static class DeletePage
{
    public static bool CanDelete()
    {
        return OpenJob.IsOpen && PageSelected() && RenameIsClosed();
    }

    public static void Run(Window window)
    {
        if (!CanDelete() || window is null)
            return;

        var pageId = LastPage.ShownPageId;
        var deleteTiff = ConfirmTiff(window);
        if (deleteTiff is null)
            return;

        try
        {
            var folder = JobStore.OpenFolder;
            var filePath = new PageStore().Delete(pageId);
            if (deleteTiff.Value)
                RemoveTiffUnderPages(folder, filePath);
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

        ShowCurrent(window);
    }

    private static bool PageSelected()
    {
        return !string.IsNullOrEmpty(LastPage.ShownPageId);
    }

    private static bool RenameIsClosed()
    {
        return true;
    }

    private static bool? ConfirmTiff(Window window)
    {
        var answer = MessageBox.Show(
            window,
            "Delete the TIFF under pages?",
            "Delete Page",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (answer == MessageBoxResult.Yes)
            return true;

        if (answer == MessageBoxResult.No)
            return false;

        return null;
    }

    private static void ShowCurrent(Window window)
    {
        if (!OpenJob.IsOpen)
        {
            LastPage.ClearShown();
            return;
        }

        try
        {
            var header = new JobStore().ReadHeader();
            LastPage.Show(window, header.Number, header.Name);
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

    private static void RemoveTiffUnderPages(string jobFolder, string filePath)
    {
        if (!TryTiffUnderPages(jobFolder, filePath, out var fullPath))
            return;

        if (File.Exists(fullPath))
            File.Delete(fullPath);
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
            if (!IsUnder(pagesRoot, candidate))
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

    private static bool IsUnder(string root, string candidate)
    {
        var prefix = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        return candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }
}
