using System.Diagnostics;
using System.Windows;
using Microsoft.Win32;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public readonly record struct MissingStoreResult(string Path, bool Removed, bool JobWrite);

public partial class MissingStore : Window
{
    private readonly string? _onlyPath;

    private string _resultPath;

    private bool _removed;

    private bool _jobWrite;

    private bool _ready;

    private bool _acting;

    private bool _closed;

    public MissingStore(string? onlyPath)
    {
        _onlyPath = onlyPath;
        _resultPath = onlyPath ?? "";
        InitializeComponent();
        Reload(closeWhenEmpty: false);
    }

    public MissingStoreResult Outcome => new(_resultPath, _removed, _jobWrite);

    public static MissingStoreResult Show(Window? owner, string? path)
    {
        List<Store> missing;
        while (true)
        {
            try
            {
                missing = Collect(path);
                break;
            }
            catch (Exception error) when (ExternalFault.Is(error))
            {
                if (ExternalFault.Show(owner, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return Passed(path);
            }
            catch (Exception)
            {
                return Passed(path);
            }
        }

        if (missing.Count == 0)
            return Passed(path);

        var dialog = new MissingStore(path);
        if (owner is not null)
        {
            dialog.Owner = owner;
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        else
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;

        dialog.ShowDialog();
        return dialog.Outcome;
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        if (_acting || _closed)
            return;

        Reload(closeWhenEmpty: true);
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (!_closed)
            RememberContinue();

        _closed = true;
        base.OnClosing(e);
    }

    private void StoreChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!_ready)
            return;

        ApplyButtons();
    }

    private void RecycleClick(object sender, RoutedEventArgs e)
    {
        while (true)
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = "shell:RecycleBinFolder",
                    UseShellExecute = true
                });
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

    private void RecreateClick(object sender, RoutedEventArgs e)
    {
        if (StoreList.SelectedItem is not Store selected || string.IsNullOrWhiteSpace(selected.Path))
            return;

        while (true)
        {
            _acting = true;
            try
            {
                var message = new AppStore().RecreateDefault();
                if (message is not null)
                {
                    Refusal.Text = message;
                    return;
                }

                _removed = false;
                _resultPath = Stored(selected.Path);
                Refusal.Text = "";
                break;
            }
            catch (Exception error) when (ExternalFault.Is(error))
            {
                if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return;
            }
            catch (Exception error)
            {
                Refusal.Text = error.Message;
                return;
            }
            finally
            {
                _acting = false;
            }
        }

        Reload(closeWhenEmpty: true);
    }

    private void RelocateClick(object sender, RoutedEventArgs e)
    {
        if (StoreList.SelectedItem is not Store selected || string.IsNullOrWhiteSpace(selected.Path))
            return;

        var dialog = new OpenFolderDialog();
        while (true)
        {
            _acting = true;
            try
            {
                if (dialog.ShowDialog(this) != true || string.IsNullOrWhiteSpace(dialog.FolderName))
                    return;

                var message = new AppStore().Relocate(selected.Path, dialog.FolderName);
                if (message is not null)
                {
                    Refusal.Text = message;
                    return;
                }

                _removed = false;
                _resultPath = Stored(dialog.FolderName);
                Refusal.Text = "";
                break;
            }
            catch (Exception error) when (ExternalFault.Is(error))
            {
                if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return;
            }
            catch (Exception error)
            {
                Refusal.Text = error.Message;
                return;
            }
            finally
            {
                _acting = false;
            }
        }

        Reload(closeWhenEmpty: true);
    }

    private void RemoveClick(object sender, RoutedEventArgs e)
    {
        if (StoreList.SelectedItem is not Store selected || string.IsNullOrWhiteSpace(selected.Path))
            return;

        while (true)
        {
            _acting = true;
            try
            {
                var message = new AppStore().Remove(selected.Path);
                if (message is not null)
                {
                    Refusal.Text = message;
                    return;
                }

                _removed = true;
                _resultPath = "";
                Refusal.Text = "";
                break;
            }
            catch (Exception error) when (ExternalFault.Is(error))
            {
                if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return;
            }
            catch (Exception error)
            {
                Refusal.Text = error.Message;
                return;
            }
            finally
            {
                _acting = false;
            }
        }

        Reload(closeWhenEmpty: true);
    }

    private void ContinueClick(object sender, RoutedEventArgs e)
    {
        RememberContinue();
        Finish();
    }

    private void Reload(bool closeWhenEmpty)
    {
        if (_closed)
            return;

        IReadOnlyList<Store> rows;
        while (true)
        {
            try
            {
                rows = Collect(_onlyPath);
                break;
            }
            catch (Exception error) when (ExternalFault.Is(error))
            {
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

        if (rows.Count == 0)
        {
            if (closeWhenEmpty)
                CloseResolved();
            return;
        }

        var keep = "";
        if (StoreList.SelectedItem is Store selected && !string.IsNullOrWhiteSpace(selected.Path))
            keep = selected.Path;

        _ready = false;
        StoreList.ItemsSource = rows;
        Store? match = null;
        foreach (var row in rows)
        {
            if (keep.Length > 0 && JobStore.PathsEqual(row.Path, keep))
            {
                match = row;
                break;
            }
        }

        StoreList.SelectedItem = match ?? rows[0];
        _ready = true;
        ApplyButtons();
    }

    private void ApplyButtons()
    {
        var selected = StoreList.SelectedItem as Store;
        var isDefault = false;
        if (selected is not null && !string.IsNullOrWhiteSpace(selected.Path))
        {
            while (true)
            {
                try
                {
                    isDefault = new AppStore().IsDefaultStore(selected.Path);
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

        var has = selected is not null;
        RecreateButton.Visibility = has && isDefault ? Visibility.Visible : Visibility.Collapsed;
        RelocateButton.Visibility = has && !isDefault ? Visibility.Visible : Visibility.Collapsed;
        RemoveButton.Visibility = has && !isDefault ? Visibility.Visible : Visibility.Collapsed;
        RecycleButton.IsEnabled = has;
        RecreateButton.IsEnabled = has && isDefault;
        RelocateButton.IsEnabled = has && !isDefault;
        RemoveButton.IsEnabled = has && !isDefault;
    }

    private void CloseResolved()
    {
        if (!_removed)
        {
            var path = _resultPath.Length > 0 ? _resultPath : _onlyPath ?? "";
            _resultPath = path;
            _jobWrite = path.Length > 0 && !AppStore.FolderMissing(path);
        }
        else
        {
            _resultPath = "";
            _jobWrite = false;
        }

        Finish();
    }

    private void RememberContinue()
    {
        var path = StoreList.SelectedItem is Store selected ? selected.Path ?? "" : "";
        if (path.Length == 0)
            path = _onlyPath ?? "";

        _removed = false;
        _resultPath = path;
        while (true)
        {
            try
            {
                _jobWrite = path.Length > 0 && (!AppStore.FolderMissing(path) || new AppStore().IsDefaultStore(path));
                break;
            }
            catch (Exception error) when (ExternalFault.Is(error))
            {
                if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                _jobWrite = path.Length > 0 && !AppStore.FolderMissing(path);
                break;
            }
            catch (Exception)
            {
                _jobWrite = path.Length > 0 && !AppStore.FolderMissing(path);
                break;
            }
        }
    }

    private void Finish()
    {
        if (_closed)
            return;

        _closed = true;
        Dispatcher.BeginInvoke(new Action(Close));
    }

    private static List<Store> Collect(string? onlyPath)
    {
        var found = new List<Store>();
        foreach (var row in new AppStore().Missing())
        {
            if (onlyPath is not null && !JobStore.PathsEqual(row.Path, onlyPath))
                continue;

            found.Add(row);
        }

        return found;
    }

    private static string Stored(string path)
    {
        foreach (var row in new AppStore().List())
        {
            if (JobStore.PathsEqual(row.Path, path))
                return row.Path;
        }

        return path;
    }

    private static MissingStoreResult Passed(string? path)
    {
        var value = path ?? "";
        var write = true;
        if (value.Length > 0)
        {
            while (true)
            {
                try
                {
                    write = !AppStore.FolderMissing(value) || new AppStore().IsDefaultStore(value);
                    break;
                }
                catch (Exception error) when (ExternalFault.Is(error))
                {
                    if (ExternalFault.Show(null, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                        continue;

                    write = !AppStore.FolderMissing(value);
                    break;
                }
                catch (Exception)
                {
                    write = !AppStore.FolderMissing(value);
                    break;
                }
            }
        }

        return new MissingStoreResult(value, false, write);
    }
}
