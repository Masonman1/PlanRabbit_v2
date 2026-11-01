using System.IO;
using System.Windows;
using Microsoft.Win32;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MoveJob
{
    private void AddStoreClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog();
        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            new AppStore().Add(dialog.FolderName);
            LoadStores();
            SelectAddedStore(dialog.FolderName);
            if (DestinationBox.SelectedItem is Store)
                Refusal.Text = "";
        }
        catch (Exception error)
        {
            Refusal.Text = error.Message;
        }
    }

    private void SelectAddedStore(string path)
    {
        foreach (var item in DestinationBox.Items)
        {
            if (item is not Store store || string.IsNullOrWhiteSpace(store.Path))
                continue;

            if (!SamePath(store.Path, path))
                continue;

            DestinationBox.SelectedItem = store;
            return;
        }
    }

    private static bool SamePath(string left, string right)
    {
        if (!TryCanonical(left, out var leftFull) || !TryCanonical(right, out var rightFull))
            return false;

        return string.Equals(leftFull, rightFull, StringComparison.OrdinalIgnoreCase);
    }

    private static bool TryCanonical(string path, out string canonical)
    {
        try
        {
            var full = Path.GetFullPath(path);
            var root = Path.GetPathRoot(full);
            if (!string.IsNullOrEmpty(root) && full.Equals(root, StringComparison.OrdinalIgnoreCase))
                canonical = full;
            else
                canonical = full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            return true;
        }
        catch (Exception error) when (error is ArgumentException or NotSupportedException or PathTooLongException or IOException)
        {
            canonical = "";
            return false;
        }
    }
}
