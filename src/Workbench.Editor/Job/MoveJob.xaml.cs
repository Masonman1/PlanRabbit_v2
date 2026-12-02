using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MoveJob : Window
{
    private readonly Dictionary<string, bool> _checked = new(StringComparer.OrdinalIgnoreCase);

    private bool _ready;

    private bool _loading;

    private readonly string _openFolder;

    public MoveJob(string openFolder)
    {
        _openFolder = openFolder ?? "";
        InitializeComponent();
        try
        {
            LoadStores();
        }
        catch (Exception error)
        {
            Refusal.Text = error.Message;
        }
    }

    private void LoadStores()
    {
        var stores = new JobStore().MoveStores();
        var sourcePath = (SourceBox.SelectedItem as Store)?.Path;
        if (string.IsNullOrWhiteSpace(sourcePath))
            sourcePath = OpenJobStore(stores, _openFolder);

        var destinationPath = (DestinationBox.SelectedItem as Store)?.Path;
        _ready = false;
        SourceBox.ItemsSource = stores;
        SourceBox.SelectedItem = Find(stores, sourcePath);
        FillDestinations(stores, destinationPath);
        _ready = true;
        if (DestinationBox.Items.Count == 0)
            Refusal.Text = "No other store is available.";

        LoadJobs();
    }

    private void FillDestinations(IReadOnlyList<Store> stores, string? keepPath)
    {
        var source = SourceBox.SelectedItem as Store;
        var offered = new List<Store>();
        foreach (var store in stores)
        {
            if (source is not null && JobStore.PathsEqual(store.Path, source.Path))
                continue;

            offered.Add(store);
        }

        DestinationBox.ItemsSource = offered;
        DestinationBox.SelectedItem = Find(offered, keepPath);
    }

    private void LoadJobs()
    {
        if (SourceBox.SelectedItem is not Store source || string.IsNullOrWhiteSpace(source.Path))
        {
            ShowJobs(Array.Empty<JobRecord>());
            return;
        }

        var destination = "";
        if (DestinationBox.SelectedItem is Store chosen && !string.IsNullOrWhiteSpace(chosen.Path))
            destination = chosen.Path;

        try
        {
            ShowJobs(new JobStore().MoveJobs(source.Path, destination));
        }
        catch (Exception error)
        {
            ShowJobs(Array.Empty<JobRecord>());
            Refusal.Text = error.Message;
        }
    }

    private void ShowJobs(IReadOnlyList<JobRecord> jobs)
    {
        CaptureChecks();
        _loading = true;
        JobList.Items.Clear();
        foreach (var job in jobs)
        {
            var choice = ToChoice(job);
            var box = new CheckBox
            {
                Content = LabelFor(choice),
                Tag = choice,
                IsChecked = choice.Checked,
                Margin = new Thickness(2, 1, 2, 1)
            };
            box.Checked += JobCheckChanged;
            box.Unchecked += JobCheckChanged;
            JobList.Items.Add(box);
        }

        _loading = false;
        UpdateMove();
    }

    private void SourceChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready)
            return;

        Refusal.Text = "";
        var stores = SourceBox.ItemsSource as IReadOnlyList<Store> ?? new List<Store>();
        var keep = (DestinationBox.SelectedItem as Store)?.Path;
        _ready = false;
        FillDestinations(stores, keep);
        _ready = true;
        if (DestinationBox.Items.Count == 0)
            Refusal.Text = "No other store is available.";

        LoadJobs();
    }

    private void DestinationChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready)
            return;

        Refusal.Text = "";
        LoadJobs();
    }

    private void JobCheckChanged(object sender, RoutedEventArgs e)
    {
        if (_loading)
            return;

        if (sender is not CheckBox box || box.Tag is not Choice choice)
            return;

        choice.Checked = box.IsChecked == true;
        Remember(choice);
        UpdateMove();
    }

    private void MoveClick(object sender, RoutedEventArgs e)
    {
        if (SourceBox.SelectedItem is not Store source || string.IsNullOrWhiteSpace(source.Path))
            return;

        if (DestinationBox.SelectedItem is not Store destination || string.IsNullOrWhiteSpace(destination.Path))
            return;

        if (JobStore.PathsEqual(source.Path, destination.Path))
        {
            Refusal.Text = "The destination cannot be the source.";
            return;
        }

        var chosen = CheckedJobs();
        if (chosen.Count == 0)
            return;

        if (Owner is not MainWindow main)
        {
            Refusal.Text = "Move Job needs its owner window.";
            return;
        }

        var openFolder = _openFolder;
        var moved = 0;
        foreach (var job in chosen)
        {
            var wasOpen = openFolder.Length > 0 && JobStore.PathsEqual(job.FolderPath, openFolder);
            var message = main.Session.Move(main, job.FolderPath, destination.Path);
            openFolder = main.Session.Folder;
            if (message is not null)
            {
                LoadJobs();
                Refusal.Text = JobRefusal(job, message, moved);
                return;
            }

            moved++;
            if (!wasOpen)
                continue;

            try
            {
                new AppPreference().Write(new Preference
                {
                    Key = AppPreference.LastJobKey,
                    Value = main.Session.Folder
                });
            }
            catch (Exception error)
            {
                LoadJobs();
                Refusal.Text = error.Message;
                return;
            }
        }

        DialogResult = true;
    }

    private void UpdateMove()
    {
        MoveButton.IsEnabled = SourceBox.SelectedItem is Store source
            && DestinationBox.SelectedItem is Store destination
            && !string.IsNullOrWhiteSpace(source.Path)
            && !string.IsNullOrWhiteSpace(destination.Path)
            && !JobStore.PathsEqual(source.Path, destination.Path)
            && CheckedJobs().Count > 0;
    }

    private static string OpenJobStore(IReadOnlyList<Store> stores, string open)
    {
        if (open.Length == 0)
            return "";

        var parent = Path.GetDirectoryName(open);
        if (string.IsNullOrEmpty(parent))
            return "";

        foreach (var store in stores)
        {
            if (JobStore.PathsEqual(store.Path, parent))
                return store.Path;
        }

        return "";
    }

    private static Store? Find(IEnumerable<Store> stores, string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return null;

        foreach (var store in stores)
        {
            if (JobStore.PathsEqual(store.Path, path))
                return store;
        }

        return null;
    }

    private static string LabelFor(Choice choice)
    {
        var number = choice.Number.ToString(CultureInfo.InvariantCulture);
        if (choice.Name.Length == 0)
            return number;

        return number + "  " + choice.Name;
    }

    private static string JobRefusal(Choice job, string reason, int moved)
    {
        var number = job.Number.ToString(CultureInfo.InvariantCulture);
        var who = job.Name.Length == 0 ? number : number + " " + job.Name;
        var count = moved.ToString(CultureInfo.InvariantCulture);
        return who + " was not moved. " + reason + " " + count + " moved.";
    }
}
