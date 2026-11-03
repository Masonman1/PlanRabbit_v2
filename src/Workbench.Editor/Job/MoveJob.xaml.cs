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

    public MoveJob()
    {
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
            sourcePath = OpenJobStore(stores);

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

        if (Owner is not Window window)
        {
            Refusal.Text = "Move Job needs its owner window.";
            return;
        }

        var openFolder = JobStore.OpenFolder;
        var moved = 0;
        string? opened = null;
        foreach (var job in chosen)
        {
            var wasOpen = openFolder.Length > 0 && JobStore.PathsEqual(job.FolderPath, openFolder);
            var dropped = false;
            string folder;
            try
            {
                folder = new JobStore().MoveTo(job.FolderPath, destination.Path, () =>
                {
                    dropped = true;
                    DropPageFiles(window);
                });
            }
            catch (Exception error)
            {
                var text = JobRefusal(job, error.Message, moved);
                if (opened is not null)
                    text = Reopen(window, opened, text);
                else if (dropped)
                    text = Reopen(window, job.FolderPath, text);

                LoadJobs();
                Refusal.Text = text;
                return;
            }

            moved++;
            if (wasOpen)
                opened = folder;
        }

        if (opened is null)
        {
            DialogResult = true;
            return;
        }

        var problem = Reopen(window, opened, "");
        if (problem.Length == 0)
        {
            DialogResult = true;
            return;
        }

        LoadJobs();
        Refusal.Text = problem;
    }

    private string Reopen(Window window, string folder, string prefix)
    {
        try
        {
            new AppPreference().Write(new Preference
            {
                Key = AppPreference.LastJobKey,
                Value = folder
            });
            OpenJob.OpenFolder(window, folder);
            return prefix;
        }
        catch (Exception error)
        {
            var text = Join(prefix, error.Message);
            if (!JobStore.IsOpen)
            {
                try
                {
                    OpenJob.OpenFolder(window, folder);
                    return prefix;
                }
                catch (Exception openError)
                {
                    text = Join(text, openError.Message);
                }
            }

            return text;
        }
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

    private List<Choice> CheckedJobs()
    {
        var chosen = new List<Choice>();
        foreach (var item in JobList.Items)
        {
            if (item is not CheckBox box || box.Tag is not Choice choice || box.IsChecked != true)
                continue;

            choice.Checked = true;
            chosen.Add(choice);
        }

        return chosen;
    }

    private void CaptureChecks()
    {
        foreach (var item in JobList.Items)
        {
            if (item is not CheckBox box || box.Tag is not Choice choice)
                continue;

            choice.Checked = box.IsChecked == true;
            Remember(choice);
        }
    }

    private Choice ToChoice(JobRecord job)
    {
        var folder = job.FolderPath ?? "";
        var choice = new Choice
        {
            Number = job.Number,
            Name = job.Name ?? "",
            FolderPath = folder,
            Checked = StartsChecked(folder)
        };
        Remember(choice);
        return choice;
    }

    private bool StartsChecked(string folder)
    {
        if (JobStore.TryCanonical(folder, out var key) && _checked.TryGetValue(key, out var stored))
            return stored;

        return JobStore.PathsEqual(folder, JobStore.OpenFolder);
    }

    private void Remember(Choice choice)
    {
        if (!JobStore.TryCanonical(choice.FolderPath, out var key))
            return;

        _checked[key] = choice.Checked;
    }

    private static string OpenJobStore(IReadOnlyList<Store> stores)
    {
        var open = JobStore.OpenFolder;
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

    private static string Join(string left, string right)
    {
        if (left.Length == 0)
            return right;

        if (right.Length == 0)
            return left;

        return left + " " + right;
    }

    private static void DropPageFiles(Window window)
    {
        if (window is MainWindow main)
            main.Sheet.DropPageFiles();
    }

    private sealed class Choice
    {
        public bool Checked { get; set; }

        public long Number { get; set; }

        public string Name { get; set; } = "";

        public string FolderPath { get; set; } = "";
    }
}
