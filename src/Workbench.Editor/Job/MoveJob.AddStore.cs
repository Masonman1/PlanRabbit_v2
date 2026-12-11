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
            var message = new AppStore().Add(dialog.FolderName);
            if (message is not null)
            {
                Refusal.Text = message;
                return;
            }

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

            if (!JobStore.PathsEqual(store.Path, path))
                continue;

            DestinationBox.SelectedItem = store;
            return;
        }
    }
}
