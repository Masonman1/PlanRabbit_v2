using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Data.Sqlite;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class OpenJob : Window
{
    private readonly List<JobRecord> _jobs = new();

    private readonly List<JobRecord> _deleted = new();

    private bool _ready;

    private bool _warning;

    public OpenJob()
    {
        InitializeComponent();
        while (true)
        {
            try
            {
                var stores = new List<string> { "" };
                stores.AddRange(new JobStore().VisibleStorePaths());
                StoreBox.ItemsSource = stores;
                StoreBox.SelectedIndex = 0;
                LoadLists();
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

        _ready = true;
        ApplyFilter();
    }

    public static bool CanMove()
    {
        if (!File.Exists(AppCatalog.DefaultPath()))
            return false;

        var count = 0;
        foreach (var store in new AppStore().List())
        {
            if (JobStore.TryCanonical(store.Path, out _))
                count++;
        }

        return count >= 2;
    }

    private void FilterChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready || _warning)
            return;

        var store = StoreBox.SelectedItem as string;
        if (!string.IsNullOrWhiteSpace(store) && AppStore.FolderMissing(store))
        {
            _warning = true;
            _ready = false;
            try
            {
            while (true)
            {
                try
                {
                    var result = MissingStore.Show(this, store);
                    ReloadStores(result);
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
            finally
            {
                _warning = false;
                _ready = true;
            }
        }

        ApplyFilter();
    }

    private void ReloadStores(MissingStoreResult result)
    {
        var stores = new List<string> { "" };
        stores.AddRange(new JobStore().VisibleStorePaths());
        var select = "";
        if (!result.Removed && !string.IsNullOrWhiteSpace(result.Path))
        {
            foreach (var path in stores)
            {
                if (JobStore.PathsEqual(path, result.Path))
                {
                    select = path;
                    break;
                }
            }
        }

        StoreBox.ItemsSource = stores;
        StoreBox.SelectedItem = select;
        LoadLists();
    }

    private void TextFindChanged(object sender, TextChangedEventArgs e)
    {
        if (!_ready)
            return;

        ApplyFilter();
    }

    private void ShowDeletedChanged(object sender, RoutedEventArgs e)
    {
        if (!_ready)
            return;

        ApplyFilter();
    }

    private void JobGridSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        ApplyButtons();
    }

    private void ApplyFilter()
    {
        var store = StoreBox.SelectedItem as string;
        var rows = ShowDeleted.IsChecked == true ? _deleted : _jobs;
        JobGrid.ItemsSource = JobStore.ApplyFilter(
            rows,
            string.IsNullOrWhiteSpace(store) ? null : store,
            CreatedFrom.SelectedDate,
            CreatedTo.SelectedDate,
            TextFind.Text);
        ApplyButtons();
    }

    private void ApplyButtons()
    {
        var deleted = ShowDeleted.IsChecked == true;
        var selected = JobGrid.SelectedItem is JobRecord;
        OpenButton.IsEnabled = selected;
        DeleteButton.IsEnabled = selected && !deleted;
        RestoreButton.IsEnabled = selected && deleted;
    }

    private void OpenClick(object sender, RoutedEventArgs e)
    {
        if (JobGrid.SelectedItem is not JobRecord row || string.IsNullOrWhiteSpace(row.FolderPath))
            return;

        if (Owner is not MainWindow main)
        {
            Refusal.Text = "Open Job needs its owner window.";
            return;
        }

        if (!JobStore.TryCanonical(row.FolderPath, out var folder))
        {
            Refusal.Text = "Path does not exist.";
            return;
        }

        if (!JobStore.IsComplete(folder))
        {
            Refusal.Text = "Incomplete job folder is refused.";
            return;
        }

        var message = main.Session.Open(main, folder);
        if (ExternalFault.WasShown(message))
            return;

        if (message is not null)
        {
            Refusal.Text = message;
            return;
        }

        while (true)
        {
            try
            {
                new AppPreference().Write(new Preference
                {
                    Key = AppPreference.LastJobKey,
                    Value = folder
                });
                break;
            }
            catch (Exception error) when ((error is IOException or UnauthorizedAccessException or SqliteException) && ExternalFault.Is(error))
            {
                if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                DialogResult = true;
                return;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or SqliteException)
            {
                MessageBox.Show(
                    this,
                    "The job was opened. The last-job write failed. " + error.Message,
                    "Open Job",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                DialogResult = true;
                return;
            }
        }

        string? storeMessage;
        while (true)
        {
            try
            {
                storeMessage = new AppStore().WriteLastStore(row.StorePath);
                break;
            }
            catch (Exception error) when ((error is IOException or UnauthorizedAccessException or SqliteException) && ExternalFault.Is(error))
            {
                if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                DialogResult = true;
                return;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or SqliteException)
            {
                MessageBox.Show(
                    this,
                    "The job was opened. The last-store write failed. " + error.Message,
                    "Open Job",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                DialogResult = true;
                return;
            }
        }

        if (storeMessage is not null)
        {
            MessageBox.Show(
                this,
                "The job was opened. The last-store write failed. " + storeMessage,
                "Open Job",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            DialogResult = true;
            return;
        }

        DialogResult = true;
    }

    private void DeleteClick(object sender, RoutedEventArgs e)
    {
        if (ShowDeleted.IsChecked == true)
            return;

        if (JobGrid.SelectedItem is not JobRecord row || string.IsNullOrWhiteSpace(row.FolderPath))
            return;

        var who = JobLabel(row);
        var answer = MessageBox.Show(
            this,
            "Delete " + who + "? It can be restored.",
            "Delete Job",
            MessageBoxButton.OKCancel,
            MessageBoxImage.Question);
        if (answer != MessageBoxResult.OK)
            return;

        if (Owner is not MainWindow main)
        {
            Refusal.Text = "Open Job needs its owner window.";
            return;
        }

        var folder = row.FolderPath;
        var wasOpen = main.Session.Phase == JobSession.State.Open
            && JobStore.PathsEqual(folder, main.Session.Folder);
        var message = main.Session.SoftDelete(main, folder);
        if (ExternalFault.WasShown(message))
            return;

        if (message is not null)
        {
            Refusal.Text = message;
            return;
        }

        var note = "";
        var noted = false;
        if (wasOpen)
        {
            while (true)
            {
                try
                {
                    ClearLastJob(folder);
                    break;
                }
                catch (Exception error) when (ExternalFault.Is(error))
                {
                    if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                        continue;

                    note = error.Message ?? "";
                    noted = true;
                    break;
                }
                catch (Exception error)
                {
                    note = error.Message;
                    break;
                }
            }
        }

        _jobs.RemoveAll(job => JobStore.PathsEqual(job.FolderPath, folder));
        while (true)
        {
            try
            {
                var deleted = new JobStore().ListDeleted();
                _deleted.Clear();
                _deleted.AddRange(deleted);
                break;
            }
            catch (Exception error) when (ExternalFault.Is(error))
            {
                if (noted || note.Length > 0)
                {
                    ExternalFault.Show(this, note, ExternalFault.Escape.Cancel, false);
                    noted = true;
                    break;
                }

                if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                noted = true;
                break;
            }
            catch (Exception error)
            {
                note = note.Length == 0 ? error.Message : note + " " + error.Message;
                break;
            }
        }

        if (noted)
            note = "";

        ApplyFilter();
        Refusal.Text = note;
    }

    private void RestoreClick(object sender, RoutedEventArgs e)
    {
        if (ShowDeleted.IsChecked != true)
            return;

        if (JobGrid.SelectedItem is not JobRecord row || string.IsNullOrWhiteSpace(row.FolderPath))
            return;

        var who = JobLabel(row);
        var answer = MessageBox.Show(
            this,
            "Restore " + who + "?",
            "Restore Job",
            MessageBoxButton.OKCancel,
            MessageBoxImage.Question);
        if (answer != MessageBoxResult.OK)
            return;

        if (Owner is not MainWindow main)
        {
            Refusal.Text = "Open Job needs its owner window.";
            return;
        }

        var folder = row.FolderPath;
        var wasOpen = main.Session.Phase == JobSession.State.Open
            && JobStore.PathsEqual(folder, main.Session.Folder);
        var message = main.Session.Restore(main, folder);
        if (ExternalFault.WasShown(message))
            return;

        if (message is not null)
        {
            Refusal.Text = message;
            return;
        }

        var note = "";
        var noted = false;
        if (wasOpen)
        {
            while (true)
            {
                try
                {
                    ClearLastJob(folder);
                    break;
                }
                catch (Exception error) when (ExternalFault.Is(error))
                {
                    if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                        continue;

                    note = error.Message ?? "";
                    noted = true;
                    break;
                }
                catch (Exception error)
                {
                    note = error.Message;
                    break;
                }
            }
        }

        while (true)
        {
            try
            {
                LoadLists();
                break;
            }
            catch (Exception error) when (ExternalFault.Is(error))
            {
                if (noted || note.Length > 0)
                {
                    ExternalFault.Show(this, note, ExternalFault.Escape.Cancel, false);
                    return;
                }

                if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return;
            }
            catch (Exception error)
            {
                Refusal.Text = error.Message;
                return;
            }
        }

        if (noted)
            note = "";

        if (ShowDeleted.IsChecked == true)
            ShowDeleted.IsChecked = false;
        else
            ApplyFilter();

        Refusal.Text = note;
    }

    private void LoadLists()
    {
        _jobs.Clear();
        _deleted.Clear();
        var store = new JobStore();
        _jobs.AddRange(store.ListVisible());
        _deleted.AddRange(store.ListDeleted());
    }

    private static void ClearLastJob(string folder)
    {
        var preference = new AppPreference();
        var current = preference.Read(AppPreference.LastJobKey)?.Value ?? "";
        if (current.Length == 0 || !JobStore.PathsEqual(current, folder))
            return;

        preference.Write(new Preference
        {
            Key = AppPreference.LastJobKey,
            Value = ""
        });
    }

    private static string JobLabel(JobRecord row)
    {
        var number = row.Number.ToString(CultureInfo.InvariantCulture);
        var name = row.Name ?? "";
        if (name.Length == 0)
            return number;

        return number + " " + name;
    }
}
