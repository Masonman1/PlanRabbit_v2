using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class OpenJob : Window
{
    private readonly List<JobRecord> _jobs = new();

    private readonly List<JobRecord> _deleted = new();

    private bool _ready;

    private string _openFolder;

    public OpenJob(string openFolder)
    {
        _openFolder = openFolder ?? "";
        InitializeComponent();
        try
        {
            var stores = new List<string> { "" };
            stores.AddRange(new JobStore().VisibleStorePaths());
            StoreBox.ItemsSource = stores;
            StoreBox.SelectedIndex = 0;
            LoadLists();
        }
        catch (Exception error)
        {
            Refusal.Text = error.Message;
        }

        _ready = true;
        ApplyFilter();
    }

    public static bool IsOpen(string? folder)
    {
        return !string.IsNullOrEmpty(folder);
    }

    public static bool CanMove(string? folder)
    {
        if (!IsOpen(folder))
            return false;

        try
        {
            return new AppStore().List().Count >= 2;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static void OpenFolder(Window window, string path, string? openFolder, Action<string>? opened = null)
    {
        _ = openFolder;
        if (window is not MainWindow main)
            throw new InvalidOperationException("Open Job needs its owner window.");

        var message = main.Session.Open(main, path, opened);
        if (message is not null)
            throw new InvalidOperationException(message);
    }

    private void FilterChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready)
            return;

        ApplyFilter();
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

        string folder;
        try
        {
            folder = Path.GetFullPath(row.FolderPath);
        }
        catch (Exception error)
        {
            Refusal.Text = error.Message;
            return;
        }

        var message = main.Session.Open(main, folder, null);
        if (message is not null)
        {
            Refusal.Text = message;
            return;
        }

        try
        {
            new AppPreference().Write(new Preference
            {
                Key = AppPreference.LastJobKey,
                Value = folder
            });
            new AppStore().WriteLastStore(row.StorePath);
        }
        catch (Exception error)
        {
            Refusal.Text = error.Message;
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

        var folder = Path.GetFullPath(row.FolderPath);
        var openFolder = _openFolder;
        var wasOpen = openFolder.Length > 0 && JobStore.PathsEqual(folder, openFolder);
        MainWindow? main = null;
        Action? releaseOpen = null;
        var dropped = false;
        if (wasOpen)
        {
            if (Owner is not MainWindow owner)
            {
                Refusal.Text = "Open Job needs its owner window.";
                return;
            }

            main = owner;
            releaseOpen = () =>
            {
                dropped = true;
                owner.Sheet.DropPageFiles();
                owner._openFolder = "";
                owner.ClearPagePane();
            };
        }

        try
        {
            new JobStore().SoftDelete(openFolder, folder, wasOpen ? main?._jobHandle : null, releaseOpen);
        }
        catch (Exception error)
        {
            if (dropped && main is not null)
            {
                try
                {
                    OpenFolder(main, folder, openFolder, full => main._openFolder = full);
                }
                catch (Exception openError)
                {
                    Refusal.Text = error.Message + " " + openError.Message;
                    return;
                }
            }

            Refusal.Text = error.Message;
            return;
        }

        var note = "";
        if (wasOpen)
        {
            _openFolder = "";
            SheetView.ClearOverlayCaches();
            try
            {
                LastPage.ClearShown(main, "");
                ClearLastJob(folder);
            }
            catch (Exception error)
            {
                note = error.Message;
            }
        }

        _jobs.RemoveAll(job => JobStore.PathsEqual(job.FolderPath, folder));
        try
        {
            var deleted = new JobStore().ListDeleted();
            _deleted.Clear();
            _deleted.AddRange(deleted);
        }
        catch (Exception error)
        {
            note = note.Length == 0 ? error.Message : note + " " + error.Message;
        }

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

        var folder = Path.GetFullPath(row.FolderPath);
        var openFolder = _openFolder;
        var wasOpen = openFolder.Length > 0 && JobStore.PathsEqual(folder, openFolder);
        MainWindow? main = null;
        Action? releaseOpen = null;
        var dropped = false;
        if (wasOpen)
        {
            if (Owner is not MainWindow owner)
            {
                Refusal.Text = "Open Job needs its owner window.";
                return;
            }

            main = owner;
            releaseOpen = () =>
            {
                dropped = true;
                owner.Sheet.DropPageFiles();
                owner._openFolder = "";
                owner.ClearPagePane();
            };
        }

        try
        {
            new JobStore().Restore(openFolder, null, folder, wasOpen ? main?._jobHandle : null, releaseOpen);
        }
        catch (Exception error)
        {
            if (dropped && main is not null)
            {
                try
                {
                    OpenFolder(main, folder, openFolder, full => main._openFolder = full);
                }
                catch (Exception openError)
                {
                    Refusal.Text = error.Message + " " + openError.Message;
                    return;
                }
            }

            Refusal.Text = error.Message;
            return;
        }

        var note = "";
        if (wasOpen)
        {
            _openFolder = "";
            SheetView.ClearOverlayCaches();
            try
            {
                LastPage.ClearShown(main, "");
                ClearLastJob(folder);
            }
            catch (Exception error)
            {
                note = error.Message;
            }
        }

        try
        {
            LoadLists();
        }
        catch (Exception error)
        {
            Refusal.Text = error.Message;
            return;
        }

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
        var current = preference.Read(AppPreference.LastJobKey).Value ?? "";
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
