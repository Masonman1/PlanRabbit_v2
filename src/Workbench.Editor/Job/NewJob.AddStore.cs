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

        while (true)
        {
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
                Refusal.Text = "";
                break;
            }
            catch (Exception error) when (ExternalFault.Is(error))
            {
                if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                break;
            }
            catch (Exception error)
            {
                Refusal.Text = error.Message;
                break;
            }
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
