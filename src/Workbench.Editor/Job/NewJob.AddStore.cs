using System.Windows;
using Microsoft.Win32;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class NewJob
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
            Refusal.Text = "";
        }
        catch (Exception error)
        {
            Refusal.Text = error.Message;
        }
    }

    private void SelectAddedStore(string path)
    {
        foreach (var item in StoreBox.Items)
        {
            if (item is not Store store || !SamePath(store.Path, path))
                continue;

            StoreBox.SelectedItem = store;
            return;
        }
    }
}
