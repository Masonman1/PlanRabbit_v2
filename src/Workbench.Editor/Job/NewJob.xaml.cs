using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class NewJob : Window
{
    private static readonly string[] CloudSegmentNames =
    {
        "Dropbox",
        "iCloudDrive",
        "iCloud",
        "Google Drive",
        "Creative Cloud Files",
        "Box Sync",
        "Box",
        "pCloud Drive",
        "MEGA"
    };

    private readonly ObservableCollection<string> _pdfs = new();

    public NewJob()
    {
        InitializeComponent();
        PdfList.ItemsSource = _pdfs;
        try
        {
            LoadStores();
            NumberBox.Text = new JobNumber().Next().ToString(CultureInfo.InvariantCulture);
        }
        catch (Exception error)
        {
            Refusal.Text = error.Message;
        }
    }

    public static bool ImportRunning { get; private set; }

    public string Folder { get; private set; } = "";

    protected override void OnClosing(CancelEventArgs e)
    {
        if (ImportRunning)
            e.Cancel = true;

        base.OnClosing(e);
    }

    private void LoadStores()
    {
        var offered = new List<Store>();
        foreach (var store in new AppStore().List())
        {
            if (string.IsNullOrWhiteSpace(store.Path) || !TryCanonical(store.Path, out var canonical))
                continue;

            if (IsCloudSync(canonical))
                continue;

            offered.Add(store);
        }

        StoreBox.ItemsSource = offered;
        var last = new AppStore().ReadLastStore();
        foreach (var store in offered)
        {
            if (!SamePath(store.Path, last))
                continue;

            StoreBox.SelectedItem = store;
            break;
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

        string full;
        try
        {
            full = Path.GetFullPath(fileName);
        }
        catch (Exception error) when (error is ArgumentException or NotSupportedException or PathTooLongException or IOException)
        {
            return;
        }

        if (!full.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            return;

        if (_pdfs.Any(path => path.Equals(full, StringComparison.OrdinalIgnoreCase)))
            return;

        _pdfs.Add(full);
    }

    private void AcceptClick(object sender, RoutedEventArgs e)
    {
        if (ImportRunning)
            return;

        if (!TryReadForm(out var store, out var number, out var name) || store is null)
            return;

        if (number == 0)
        {
            Refusal.Text = "Zero number is refused.";
            return;
        }

        string folder;
        try
        {
            folder = JobFolder.Ensure(store.Path, number, name);
            new JobStore().CopyOnce(folder);
        }
        catch (Exception error)
        {
            Refusal.Text = error.Message;
            return;
        }

        var storePath = store.Path;
        var pdfs = _pdfs.ToList();
        ImportRunning = true;
        Refusal.Text = "";
        try
        {
            Task.Run(() => Import(folder, storePath, pdfs));
        }
        catch (Exception error)
        {
            ImportRunning = false;
            Refusal.Text = error.Message;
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

        if (_pdfs.Count == 0)
        {
            Refusal.Text = "At least one PDF is required.";
            return false;
        }

        store = selected;
        Refusal.Text = "";
        return true;
    }

    private void Import(string folder, string storePath, List<string> pdfs)
    {
        try
        {
            Ingest.Import(folder, pdfs);
        }
        catch (Exception error)
        {
            DeleteNewFolder(folder);
            Report(error.Message);
            return;
        }

        try
        {
            new AppPreference().Write(new Preference
            {
                Key = AppPreference.LastJobKey,
                Value = folder
            });
            new AppStore().WriteLastStore(storePath);
        }
        catch (Exception error)
        {
            Report(error.Message);
            return;
        }

        CloseWith(folder);
    }

    private void Report(string message)
    {
        try
        {
            Dispatcher.Invoke(() =>
            {
                ImportRunning = false;
                Refusal.Text = message;
            });
        }
        catch (InvalidOperationException)
        {
            ImportRunning = false;
        }
    }

    private void CloseWith(string folder)
    {
        try
        {
            Dispatcher.Invoke(() =>
            {
                Folder = folder;
                ImportRunning = false;
                DialogResult = true;
            });
        }
        catch (InvalidOperationException)
        {
            ImportRunning = false;
        }
    }

    private static void DeleteNewFolder(string folder)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
            }

            if (!Directory.Exists(folder))
                return;

            GC.Collect();
            GC.WaitForPendingFinalizers();
            Thread.Sleep(100);
        }
    }

    private static bool SamePath(string left, string right)
    {
        if (!TryCanonical(left, out var leftFull) || !TryCanonical(right, out var rightFull))
            return false;

        return string.Equals(leftFull, rightFull, StringComparison.OrdinalIgnoreCase);
    }

    private static string Canonical(string path)
    {
        var full = Path.GetFullPath(path);
        var root = Path.GetPathRoot(full);
        if (!string.IsNullOrEmpty(root) && full.Equals(root, StringComparison.OrdinalIgnoreCase))
            return full;

        return full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    private static bool TryCanonical(string path, out string canonical)
    {
        try
        {
            canonical = Canonical(path);
            return true;
        }
        catch (Exception error) when (error is ArgumentException or NotSupportedException or PathTooLongException or IOException)
        {
            canonical = "";
            return false;
        }
    }

    private static bool IsCloudSync(string canonical)
    {
        if (IsUnderOneDriveEnvironment(canonical))
            return true;

        foreach (var segment in canonical.Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
            StringSplitOptions.RemoveEmptyEntries))
        {
            if (segment.StartsWith("OneDrive", StringComparison.OrdinalIgnoreCase))
                return true;

            foreach (var cloudName in CloudSegmentNames)
            {
                if (segment.Equals(cloudName, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }

        return false;
    }

    private static bool IsUnderOneDriveEnvironment(string canonical)
    {
        var variables = Environment.GetEnvironmentVariables();
        foreach (var key in variables.Keys)
        {
            if (key is not string variableName || !variableName.StartsWith("OneDrive", StringComparison.OrdinalIgnoreCase))
                continue;

            if (variables[key] is not string value || string.IsNullOrWhiteSpace(value))
                continue;

            if (!TryCanonical(value, out var root))
                continue;

            if (IsUnder(canonical, root))
                return true;
        }

        return false;
    }

    private static bool IsUnder(string candidate, string root)
    {
        if (candidate.Equals(root, StringComparison.OrdinalIgnoreCase))
            return true;

        var prefix = root.EndsWith(Path.DirectorySeparatorChar)
            ? root
            : root + Path.DirectorySeparatorChar;
        return candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }
}
