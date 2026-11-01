using System.Windows;
using System.Windows.Controls;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MoveJob : Window
{
    public MoveJob()
    {
        InitializeComponent();
        LoadDestinations();
    }

    private void LoadDestinations()
    {
        try
        {
            var destinations = new JobStore().MoveDestinations();
            StoreBox.ItemsSource = destinations;
            if (destinations.Count == 0)
                Refusal.Text = "No other store is available.";
        }
        catch (Exception error)
        {
            Refusal.Text = error.Message;
        }
    }

    private void StoreChanged(object sender, SelectionChangedEventArgs e)
    {
        MoveButton.IsEnabled = StoreBox.SelectedItem is Store;
    }

    private void MoveClick(object sender, RoutedEventArgs e)
    {
        if (StoreBox.SelectedItem is not Store store || string.IsNullOrWhiteSpace(store.Path))
            return;

        if (Owner is not Window window)
        {
            Refusal.Text = "Move Job needs its owner window.";
            return;
        }

        string folder;
        try
        {
            folder = new JobStore().MoveTo(store.Path, () => DropPageFiles(window));
        }
        catch (Exception error)
        {
            Refusal.Text = error.Message;
            return;
        }

        try
        {
            new AppPreference().Write(new Preference
            {
                Key = AppPreference.LastJobKey,
                Value = folder
            });
            OpenJob.OpenFolder(window, folder);
            DialogResult = true;
        }
        catch (Exception error)
        {
            Refusal.Text = error.Message;
            if (!JobStore.IsOpen)
            {
                try
                {
                    OpenJob.OpenFolder(window, folder);
                }
                catch (Exception openError)
                {
                    Refusal.Text = error.Message + " " + openError.Message;
                }
            }
        }
    }

    private static void DropPageFiles(Window window)
    {
        if (window is MainWindow main)
            main.Sheet.DropPageFiles();
    }
}
