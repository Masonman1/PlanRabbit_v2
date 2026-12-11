using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class NewJob : Window
{
    private readonly ObservableCollection<string> _pdfs = new();

    private bool _ready;

    private bool _warning;

    public NewJob()
    {
        InitializeComponent();
        PdfList.ItemsSource = _pdfs;
        LoadStores();
        NumberBox.Text = new JobNumber().Next().ToString(CultureInfo.InvariantCulture);
    }

    public string Folder { get; private set; } = "";

    public string StorePath { get; private set; } = "";

    public IReadOnlyList<string> Pdfs { get; private set; } = Array.Empty<string>();

    private void LoadStores()
    {
        var offered = new List<Store>();
        foreach (var store in new AppStore().List())
        {
            if (string.IsNullOrWhiteSpace(store.Path) || !JobStore.TryCanonical(store.Path, out var canonical))
                continue;

            if (JobStore.IsHiddenCloud(canonical))
                continue;

            offered.Add(store);
        }

        StoreBox.ItemsSource = offered;
        var last = new AppStore().ReadLastStore();
        if (string.IsNullOrEmpty(last))
            return;

        foreach (var store in offered)
        {
            if (!SamePath(store.Path, last))
                continue;

            StoreBox.SelectedItem = store;
            break;
        }
    }

    private void WindowLoaded(object sender, RoutedEventArgs e)
    {
        WarnForSelection();
        _ready = true;
    }

    private void StoreChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready)
            return;

        WarnForSelection();
    }

    private void WarnForSelection()
    {
        if (_warning)
            return;

        if (StoreBox.SelectedItem is not Store selected || string.IsNullOrWhiteSpace(selected.Path))
            return;

        if (!AppStore.FolderMissing(selected.Path))
            return;

        _warning = true;
        var wasReady = _ready;
        _ready = false;
        try
        {
        while (true)
        {
            try
            {
                var result = MissingStore.Show(this, selected.Path);
                LoadStores();
                if (!result.Removed && !string.IsNullOrWhiteSpace(result.Path))
                    SelectAddedStore(result.Path);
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
            _ready = wasReady;
        }
    }

    private Store? ResolveStore(Store store)
    {
        if (!AppStore.FolderMissing(store.Path))
            return store;

        while (true)
        {
            try
            {
                if (new AppStore().IsDefaultStore(store.Path))
                    return store;

                break;
            }
            catch (Exception error) when (ExternalFault.Is(error))
            {
                if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return null;
            }
            catch (Exception error)
            {
                Refusal.Text = error.Message;
                return null;
            }
        }

        _warning = true;
        var wasReady = _ready;
        _ready = false;
        try
        {
        while (true)
        {
            try
            {
                var result = MissingStore.Show(this, store.Path);
                LoadStores();
                if (result.Removed || string.IsNullOrWhiteSpace(result.Path) || AppStore.FolderMissing(result.Path))
                {
                    if (!result.Removed && !string.IsNullOrWhiteSpace(result.Path))
                        SelectAddedStore(result.Path);
                    return null;
                }

                SelectAddedStore(result.Path);
                if (StoreBox.SelectedItem is not Store chosen || !SamePath(chosen.Path, result.Path))
                    return null;

                if (AppStore.FolderMissing(chosen.Path))
                    return null;

                return chosen;
            }
            catch (Exception error) when (ExternalFault.Is(error))
            {
                if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return null;
            }
            catch (Exception error)
            {
                Refusal.Text = error.Message;
                return null;
            }
        }
        }
        finally
        {
            _warning = false;
            _ready = wasReady;
        }
    }

    private void AddPdfClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "PDF|*.pdf",
            Multiselect = true,
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) != true)
            return;

        foreach (var fileName in dialog.FileNames)
            AddPdf(fileName);
    }

    private void AddPdf(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            return;

        if (!JobStore.TryCanonical(fileName, out var full))
            return;

        if (!full.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            return;

        if (_pdfs.Any(path => path.Equals(full, StringComparison.OrdinalIgnoreCase)))
            return;

        _pdfs.Add(full);
    }

    private void AcceptClick(object sender, RoutedEventArgs e)
    {
        if (!TryReadForm(out var store, out var number, out var name) || store is null)
            return;

        store = ResolveStore(store);
        if (store is null)
            return;

        if (string.IsNullOrWhiteSpace(store.Path) || !JobStore.TryCanonical(store.Path, out var storeCanonical))
        {
            Refusal.Text = "Path does not exist.";
            return;
        }

        if (JobStore.IsHiddenCloud(storeCanonical))
        {
            Refusal.Text = "Cloud-sync path is refused.";
            return;
        }

        var listed = false;
        foreach (var row in new AppStore().List())
        {
            if (!JobStore.PathsEqual(row.Path, storeCanonical))
                continue;

            listed = true;
            break;
        }

        if (!listed)
        {
            Refusal.Text = "Path is not in the store list.";
            return;
        }

        if (AppStore.FolderMissing(store.Path) && !new AppStore().IsDefaultStore(store.Path))
        {
            Refusal.Text = "Path does not exist.";
            return;
        }

        if (number == 0)
        {
            Refusal.Text = "Zero number is refused.";
            return;
        }

        var blank = _pdfs.Count == 0;
        var blankName = "";
        var blankWidth = 0d;
        var blankHeight = 0d;
        Ingest.BlankScale? blankScale = null;
        if (blank)
        {
            var blankDialog = new BlankPage
            {
                Owner = this
            };
            if (blankDialog.ShowDialog() != true)
                return;

            blankName = blankDialog.PageName;
            blankWidth = blankDialog.WidthInches;
            blankHeight = blankDialog.HeightInches;
            blankScale = blankDialog.Scale;
        }

        string? created = null;
        while (true)
        {
            try
            {
                var folder = JobFolder.Create(store.Path, number, name);
                created = folder;
                new JobStore().CopyOnce(folder);
                if (blank)
                    Ingest.BlankPage(folder, blankName, blankWidth, blankHeight, blankScale);

                Folder = folder;
                StorePath = store.Path;
                Pdfs = _pdfs.ToList();
                DialogResult = true;
                return;
            }
            catch (Exception error) when (ExternalFault.Is(error))
            {
                if (created is not null)
                    MainWindow.FailNewJob(created);

                created = null;
                if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return;
            }
            catch (Exception)
            {
                if (created is not null)
                    MainWindow.FailNewJob(created);

                throw;
            }
        }
    }

    private bool TryReadForm(out Store? store, out int number, out string name)
    {
        store = null;
        number = 0;
        name = NameBox.Text?.Trim() ?? "";
        if (StoreBox.SelectedItem is not Store selected || string.IsNullOrWhiteSpace(selected.Path))
        {
            Refusal.Text = "A store is required.";
            return false;
        }

        if (!int.TryParse(NumberBox.Text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
        {
            Refusal.Text = "A whole number is required.";
            return false;
        }

        if (name.Length == 0)
        {
            Refusal.Text = "A name is required.";
            return false;
        }

        if (_pdfs.Count == 0 && BlankPageBox.IsChecked != true)
        {
            Refusal.Text = "At least one PDF is required.";
            return false;
        }

        store = selected;
        Refusal.Text = "";
        return true;
    }

    private static bool SamePath(string left, string right)
    {
        return JobStore.PathsEqual(left, right);
    }
}
