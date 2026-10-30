using System.IO;
using System.Windows;
using System.Windows.Controls;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class OpenJob : Window
{
    private readonly List<JobRecord> _jobs = new();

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
            _jobs.AddRange(new JobStore().ListVisible());
        }
        catch (Exception error)
        {
            Refusal.Text = error.Message;
        }

        _ready = true;
        ApplyFilter();
    }

    public static bool IsOpen => JobStore.IsOpen;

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

            OpenFolder(window, path);
        }
        catch (Exception)
        {
        }
    }

    public static void OpenFolder(Window window, string path)
    {
        var store = new JobStore();
        store.Open(path);
        var header = store.ReadHeader();
        LastPage.Show(window, header.Number, header.Name);
    }

    public static void Release()
    {
        new JobStore().Release();
        LastPage.ClearShown();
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

    private void JobGridSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        OpenButton.IsEnabled = JobGrid.SelectedItem is JobRecord;
    }

    private void ApplyFilter()
    {
        var store = StoreBox.SelectedItem as string;
        JobGrid.ItemsSource = JobStore.ApplyFilter(
            _jobs,
            string.IsNullOrWhiteSpace(store) ? null : store,
            CreatedFrom.SelectedDate,
            CreatedTo.SelectedDate,
            TextFind.Text);
        OpenButton.IsEnabled = JobGrid.SelectedItem is JobRecord;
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
            new AppPreference().Write(new Preference
            {
                Key = AppPreference.LastJobKey,
                Value = folder
            });
            new AppStore().WriteLastStore(row.StorePath);
            OpenFolder(window, folder);
            DialogResult = true;
        }
        catch (Exception error)
        {
            Refusal.Text = error.Message;
        }
    }
}
