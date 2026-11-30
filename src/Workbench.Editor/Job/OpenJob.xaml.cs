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

    public OpenJob()
    {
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

    public static bool IsOpen => JobStore.CurrentFolder.Length > 0;

    public static bool CanMove()
    {
        if (!IsOpen)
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

    public static void ReopenLast(Window window)
    {
        try
        {
            var path = new AppPreference().Read(AppPreference.LastJobKey).Value;
            if (string.IsNullOrWhiteSpace(path) || !JobStore.IsComplete(path))
                return;

            OpenFolder(window, path, JobStore.CurrentFolder);
        }
        catch (Exception)
        {
        }
    }

    public static void OpenFolder(Window window, string path, string? openFolder)
    {
        var full = Path.GetFullPath(path);
        var open = JobStore.FolderOf(openFolder);
        var same = open.Length > 0 && JobStore.PathsEqual(open, JobStore.CurrentFolder) && JobStore.PathsEqual(full, open);
        var store = new JobStore();
        store.Open(full);
        if (!same)
            SheetView.ClearOverlayCaches();

        SheetView.PopulateOverlayCaches();
        JobRecord header;
        using (var held = JobSqlite.Open(full, SqliteOpenMode.ReadOnly))
            header = store.ReadHeader(full, held);

        LastPage.Show(window, header.Number, header.Name, LastPage.ShownPage(null));
    }

    public static void Release()
    {
        new JobStore().Release();
        LastPage.ClearShown(Application.Current?.MainWindow, "");
        SheetView.ClearOverlayCaches();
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

        if (Owner is not Window window)
        {
            Refusal.Text = "Open Job needs its owner window.";
            return;
        }

        try
        {
            var folder = Path.GetFullPath(row.FolderPath);
            var openFolder = JobStore.CurrentFolder;
            new AppPreference().Write(new Preference
            {
                Key = AppPreference.LastJobKey,
                Value = folder
            });
            new AppStore().WriteLastStore(row.StorePath);
            OpenFolder(window, folder, openFolder);
            DialogResult = true;
        }
        catch (Exception error)
        {
            Refusal.Text = error.Message;
        }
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
        var openFolder = JobStore.CurrentFolder;
        var wasOpen = openFolder.Length > 0 && JobStore.PathsEqual(folder, openFolder);
        var window = Owner as Window;
        if (wasOpen && window is null)
        {
            Refusal.Text = "Open Job needs its owner window.";
            return;
        }

        var dropped = false;
        try
        {
            new JobStore().SoftDelete(openFolder, folder, () =>
            {
                dropped = true;
                if (window is MainWindow main)
                    main.Sheet.DropPageFiles();
            });
        }
        catch (Exception error)
        {
            if (dropped && window is not null)
            {
                try
                {
                    OpenFolder(window, folder, openFolder);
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
            SheetView.ClearOverlayCaches();
            try
            {
                LastPage.ClearShown(window, "");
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
        var openFolder = JobStore.CurrentFolder;
        var wasOpen = openFolder.Length > 0 && JobStore.PathsEqual(folder, openFolder);
        var window = Owner as Window;
        if (wasOpen && window is null)
        {
            Refusal.Text = "Open Job needs its owner window.";
            return;
        }

        var dropped = false;
        try
        {
            new JobStore().Restore(openFolder, null, folder, () =>
            {
                dropped = true;
                if (window is MainWindow main)
                    main.Sheet.DropPageFiles();
            });
        }
        catch (Exception error)
        {
            if (dropped && window is not null)
            {
                try
                {
                    OpenFolder(window, folder, openFolder);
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
            SheetView.ClearOverlayCaches();
            try
            {
                LastPage.ClearShown(window, "");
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

    internal static string HeldFolder()
    {
        string? stored;
        try
        {
            stored = new AppPreference().Read(AppPreference.LastJobKey).Value;
        }
        catch (InvalidOperationException error) when (error.Message == "Preference is missing.")
        {
            stored = null;
        }

        var folder = JobStore.FolderOf(stored);
        if (folder.Length == 0 || JobStore.CurrentFolder.Length == 0)
            return "";

        return folder;
    }
}
