using System.IO;
using Microsoft.Data.Sqlite;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public sealed class JobSession
{
    public enum State
    {
        Closed,
        Opening,
        Open,
        Closing
    }

    private readonly JobStore.OpenJobHolder _handle = new();

    private string _folder = "";

    private State _phase = State.Closed;

    public State Phase => _phase;

    public string Folder => _folder;

    public string? ReopenLast(MainWindow window)
    {
        if (window is null)
            return "Open Job needs its owner window.";

        string path;
        while (true)
        {
            try
            {
                path = new AppPreference().Read(AppPreference.LastJobKey)?.Value ?? "";
                break;
            }
            catch (Exception error) when (ExternalFault.Is(error))
            {
                if (ExternalFault.Show(window, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return null;
            }
            catch (Exception error)
            {
                return error.Message;
            }
        }

        if (string.IsNullOrWhiteSpace(path) || !JobStore.IsComplete(path))
            return null;

        var opened = Open(window, path);
        if (ExternalFault.WasShown(opened))
            return null;

        return opened;
    }

    public string? CreateAndOpen(MainWindow window, string folder)
    {
        if (window is null)
            return "Open Job needs its owner window.";

        var message = Open(window, folder);
        if (message is null)
            return null;

        if (_phase is State.Opening or State.Closing)
            return message;

        if (!string.IsNullOrWhiteSpace(folder) && !JobStore.PathsEqual(folder, _folder))
            MainWindow.FailNewJob(folder);

        return message;
    }

    public string? Open(MainWindow window, string path)
    {
        if (window is null)
            return "Open Job needs its owner window.";

        if (_phase is State.Opening or State.Closing)
            return "A job is already changing.";

        var priorPhase = _phase;
        var priorFolder = _folder;
        _phase = State.Opening;

        if (!JobStore.TryCanonical(path, out var full))
        {
            _phase = priorPhase;
            return "Path does not exist.";
        }

        if (!JobStore.IsComplete(full))
        {
            _phase = priorPhase;
            return "Incomplete job folder is refused.";
        }

        var store = new JobStore();
        var replaced = false;
        while (true)
        {
            var switched = false;
            _phase = State.Opening;
            try
            {
                store.Open(_handle, full);
                switched = true;
                var same = priorPhase == State.Open && JobStore.PathsEqual(full, priorFolder);
                _folder = full;
                if (!same)
                    SheetView.ClearOverlayCaches();

                SheetView.PopulateOverlayCaches(full);
                Show(window, store, full);
                _phase = State.Open;
                return null;
            }
            catch (Exception error) when (ExternalFault.Is(error))
            {
                var cause = error.Message ?? "";
                var choice = ExternalFault.Show(window, cause, ExternalFault.Escape.Cancel);
                if (!switched)
                {
                    _phase = priorPhase;
                    if (choice == ExternalFault.Choice.Retry)
                        continue;

                    return ExternalFault.Shown;
                }

                var recovered = Restore(window, store, priorPhase, priorFolder, cause);
                if (!string.Equals(recovered, cause, StringComparison.Ordinal))
                    ExternalFault.Show(window, cause, ExternalFault.Escape.Cancel, false);

                if (choice == ExternalFault.Choice.Retry && string.Equals(recovered, cause, StringComparison.Ordinal))
                    continue;

                return ExternalFault.Shown;
            }
            catch (Exception error)
            {
                if (!switched && CorruptOpen.Is(error))
                {
                    _phase = priorPhase;
                    var choice = CorruptOpen.Show(
                        window,
                        error.Message,
                        !replaced && JobLastGood.Exists(full));
                    if (choice == CorruptOpen.Choice.Restore)
                    {
                        while (true)
                        {
                            try
                            {
                                JobLastGood.Replace(full);
                                replaced = true;
                                break;
                            }
                            catch (Exception replaceError) when (ExternalFault.Is(replaceError))
                            {
                                if (ExternalFault.Show(window, replaceError.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                                    continue;

                                return ExternalFault.Shown;
                            }
                            catch (Exception replaceError)
                            {
                                return replaceError.Message;
                            }
                        }

                        continue;
                    }

                    if (choice == CorruptOpen.Choice.Delete)
                    {
                        while (true)
                        {
                            try
                            {
                                var refused = new JobStore().SoftDelete("", full);
                                if (refused is not null)
                                    return refused;

                                return ExternalFault.Shown;
                            }
                            catch (Exception deleteError) when (ExternalFault.Is(deleteError))
                            {
                                if (ExternalFault.Show(window, deleteError.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                                    continue;

                                return ExternalFault.Shown;
                            }
                            catch (Exception deleteError)
                            {
                                return deleteError.Message;
                            }
                        }
                    }

                    if (choice == CorruptOpen.Choice.Exit)
                        return ExternalFault.Shown;

                    return error.Message;
                }

                if (!switched)
                {
                    _phase = priorPhase;
                    return error.Message;
                }

                return Restore(window, store, priorPhase, priorFolder, error.Message);
            }
        }
    }

    public string? Close(MainWindow window)
    {
        if (ExternalFault.Leaving)
            return null;

        if (window is null)
            return "Open Job needs its owner window.";

        if (_phase == State.Closed)
            return null;

        if (_phase == State.Closing)
            return "A job is already changing.";

        while (true)
        {
            _phase = State.Closing;
            try
            {
                window.ClearSheetHolds();
                new JobStore().Release(_handle);
                _folder = "";
                LastPage.ClearShown(window);
                SheetView.ClearOverlayCaches();
                _phase = State.Closed;
                return null;
            }
            catch (Exception error) when (ExternalFault.Is(error))
            {
                if (ExternalFault.Show(window, error.Message, ExternalFault.Escape.Exit) == ExternalFault.Choice.Retry)
                    continue;

                _folder = "";
                _phase = State.Closed;
                return null;
            }
            catch (Exception error)
            {
                _folder = "";
                _phase = State.Closed;
                return error.Message;
            }
        }
    }

    public string? SoftDelete(MainWindow window, string jobFolder)
    {
        if (window is null)
            return "Open Job needs its owner window.";

        if (_phase is State.Opening or State.Closing)
            return "A job is already changing.";

        if (!JobStore.TryCanonical(jobFolder, out var source))
            return "Path does not exist.";

        if (string.IsNullOrEmpty(Path.GetFileName(source)))
            return "Job folder leaf is missing.";

        if (!JobStore.IsComplete(source))
            return "Incomplete job folder is refused.";

        var parent = Path.GetDirectoryName(source);
        var parentLeaf = string.IsNullOrEmpty(parent) ? "" : Path.GetFileName(parent);
        if (parentLeaf.Equals("_deleted", StringComparison.OrdinalIgnoreCase))
            return "Job folder is already deleted.";

        var priorPhase = _phase;
        var priorFolder = _folder;
        var deletingOpen = priorPhase == State.Open && JobStore.PathsEqual(source, priorFolder);
        while (true)
        {
            if (deletingOpen)
                _phase = State.Closing;

            string? refused;
            try
            {
                if (deletingOpen)
                    CloseConnection(window);

                refused = new JobStore().SoftDelete(priorFolder, source);
            }
            catch (Exception error) when ((error is IOException
                or UnauthorizedAccessException
                or SqliteException
                or InvalidOperationException) && ExternalFault.Is(error))
            {
                var cause = error.Message ?? "";
                var choice = ExternalFault.Show(window, cause, ExternalFault.Escape.Cancel);
                if (!deletingOpen)
                {
                    if (choice == ExternalFault.Choice.Retry)
                        continue;

                    return ExternalFault.Shown;
                }

                var recovered = Restore(window, new JobStore(), priorPhase, priorFolder, cause);
                if (!string.Equals(recovered, cause, StringComparison.Ordinal))
                    ExternalFault.Show(window, cause, ExternalFault.Escape.Cancel, false);

                if (choice == ExternalFault.Choice.Retry && string.Equals(recovered, cause, StringComparison.Ordinal))
                    continue;

                return ExternalFault.Shown;
            }
            catch (Exception error) when (error is IOException
                or UnauthorizedAccessException
                or SqliteException
                or InvalidOperationException)
            {
                if (!deletingOpen)
                    return error.Message;

                return Restore(window, new JobStore(), priorPhase, priorFolder, error.Message);
            }

            if (refused is not null)
            {
                if (!deletingOpen)
                    return refused;

                return Restore(window, new JobStore(), priorPhase, priorFolder, refused);
            }

            if (!deletingOpen)
                return null;

            LeaveClosed(window);
            return null;
        }
    }

    public string? Restore(MainWindow window, string jobFolder)
    {
        if (window is null)
            return "Open Job needs its owner window.";

        if (_phase is State.Opening or State.Closing)
            return "A job is already changing.";

        if (!JobStore.TryCanonical(jobFolder, out var source))
            return "Path does not exist.";

        if (string.IsNullOrEmpty(Path.GetFileName(source)))
            return "Job folder leaf is missing.";

        if (!JobStore.IsComplete(source))
            return "Incomplete job folder is refused.";

        var parent = Path.GetDirectoryName(source);
        var parentLeaf = string.IsNullOrEmpty(parent) ? "" : Path.GetFileName(parent);
        if (!parentLeaf.Equals("_deleted", StringComparison.OrdinalIgnoreCase))
            return "Job folder is not deleted.";

        var storePath = string.IsNullOrEmpty(parent) ? "" : Path.GetDirectoryName(parent) ?? "";
        if (storePath.Length == 0)
            return "Job folder leaf is missing.";

        if (!JobStore.TryCanonical(storePath, out var storeCanonical) || !Directory.Exists(storeCanonical))
            return "Path does not exist.";

        if (JobStore.IsHiddenCloud(storeCanonical))
            return "Cloud-sync path is refused.";

        IReadOnlyList<Store> stores;
        while (true)
        {
            try
            {
                stores = new AppStore().List();
                break;
            }
            catch (Exception error) when ((error is IOException or UnauthorizedAccessException or SqliteException) && ExternalFault.Is(error))
            {
                if (ExternalFault.Show(window, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return ExternalFault.Shown;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or SqliteException)
            {
                return error.Message;
            }
        }

        var listed = false;
        foreach (var row in stores)
        {
            if (!JobStore.PathsEqual(row.Path, storeCanonical))
                continue;

            listed = true;
            break;
        }

        if (!listed)
            return "Path is not in the store list.";

        var priorPhase = _phase;
        var priorFolder = _folder;
        var restoringOpen = priorPhase == State.Open && JobStore.PathsEqual(source, priorFolder);
        while (true)
        {
            if (restoringOpen)
                _phase = State.Closing;

            string? refused;
            try
            {
                if (restoringOpen)
                    CloseConnection(window);

                refused = new JobStore().Restore(priorFolder, null, source);
            }
            catch (Exception error) when ((error is IOException
                or UnauthorizedAccessException
                or SqliteException
                or InvalidOperationException) && ExternalFault.Is(error))
            {
                var cause = error.Message ?? "";
                var choice = ExternalFault.Show(window, cause, ExternalFault.Escape.Cancel);
                if (!restoringOpen)
                {
                    if (choice == ExternalFault.Choice.Retry)
                        continue;

                    return ExternalFault.Shown;
                }

                var recovered = Restore(window, new JobStore(), priorPhase, priorFolder, cause);
                if (!string.Equals(recovered, cause, StringComparison.Ordinal))
                    ExternalFault.Show(window, cause, ExternalFault.Escape.Cancel, false);

                if (choice == ExternalFault.Choice.Retry && string.Equals(recovered, cause, StringComparison.Ordinal))
                    continue;

                return ExternalFault.Shown;
            }
            catch (Exception error) when (error is IOException
                or UnauthorizedAccessException
                or SqliteException
                or InvalidOperationException)
            {
                if (!restoringOpen)
                    return error.Message;

                return Restore(window, new JobStore(), priorPhase, priorFolder, error.Message);
            }

            if (refused is not null)
            {
                if (!restoringOpen)
                    return refused;

                return Restore(window, new JobStore(), priorPhase, priorFolder, refused);
            }

            if (!restoringOpen)
                return null;

            LeaveClosed(window);
            return null;
        }
    }

    public string? Move(MainWindow window, string jobFolder, string destinationStore)
    {
        if (window is null)
            return "Move Job needs its owner window.";

        if (_phase is State.Opening or State.Closing)
            return "A job is already changing.";

        if (!JobStore.TryCanonical(jobFolder, out var source))
            return "Path does not exist.";

        if (string.IsNullOrEmpty(Path.GetFileName(source)))
            return "Job folder leaf is missing.";

        if (!JobStore.IsComplete(source))
            return "Incomplete job folder is refused.";

        if (string.IsNullOrWhiteSpace(destinationStore))
            return "A store is required.";

        if (!JobStore.TryCanonical(destinationStore, out var destination) || !Directory.Exists(destination))
            return "Path does not exist.";

        if (JobStore.IsHiddenCloud(destination))
            return "Cloud-sync path is refused.";

        IReadOnlyList<Store> stores;
        while (true)
        {
            try
            {
                stores = new AppStore().List();
                break;
            }
            catch (Exception error) when ((error is IOException or UnauthorizedAccessException or SqliteException) && ExternalFault.Is(error))
            {
                if (ExternalFault.Show(window, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return ExternalFault.Shown;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or SqliteException)
            {
                return error.Message;
            }
        }

        var listed = false;
        foreach (var row in stores)
        {
            if (!JobStore.PathsEqual(row.Path, destination))
                continue;

            listed = true;
            break;
        }

        if (!listed)
            return "Path is not in the store list.";

        var jobParent = Path.GetDirectoryName(source) ?? "";
        if (jobParent.Length > 0 && JobStore.PathsEqual(destination, jobParent))
            return "The destination cannot be the source.";

        var priorPhase = _phase;
        var priorFolder = _folder;
        var movingOpen = priorPhase == State.Open && JobStore.PathsEqual(source, priorFolder);
        while (true)
        {
            if (movingOpen)
                _phase = State.Closing;

            string? refused;
            string target;
            try
            {
                if (movingOpen)
                    CloseConnection(window);

                refused = new JobStore().MoveTo(priorFolder, source, destination, out target);
            }
            catch (Exception error) when ((error is IOException
                or UnauthorizedAccessException
                or SqliteException
                or InvalidOperationException) && ExternalFault.Is(error))
            {
                var cause = error.Message ?? "";
                var choice = ExternalFault.Show(window, cause, ExternalFault.Escape.Cancel);
                if (!movingOpen)
                {
                    if (choice == ExternalFault.Choice.Retry)
                        continue;

                    return ExternalFault.Shown;
                }

                var recovered = Restore(window, new JobStore(), priorPhase, priorFolder, cause);
                if (!string.Equals(recovered, cause, StringComparison.Ordinal))
                    ExternalFault.Show(window, cause, ExternalFault.Escape.Cancel, false);

                if (choice == ExternalFault.Choice.Retry && string.Equals(recovered, cause, StringComparison.Ordinal))
                    continue;

                return ExternalFault.Shown;
            }
            catch (Exception error) when (error is IOException
                or UnauthorizedAccessException
                or SqliteException
                or InvalidOperationException)
            {
                if (!movingOpen)
                    return error.Message;

                return Restore(window, new JobStore(), priorPhase, priorFolder, error.Message);
            }

            if (refused is not null)
            {
                if (!movingOpen)
                    return refused;

                return Restore(window, new JobStore(), priorPhase, priorFolder, refused);
            }

            if (!movingOpen)
                return null;

            _phase = State.Closed;
            _folder = "";
            return Open(window, target);
        }
    }

    public string? SaveProperties(MainWindow window, long number, string name, string description)
    {
        if (window is null)
            return "Job Properties needs its owner window.";

        if (_phase is State.Opening or State.Closing)
            return "A job is already changing.";

        if (_phase != State.Open)
            return "A job is not open.";

        if (!JobStore.TryCanonical(_folder, out var canonical))
            return "Path does not exist.";

        if (string.IsNullOrEmpty(Path.GetFileName(canonical)))
            return "Job folder leaf is missing.";

        var priorPhase = _phase;
        var priorFolder = _folder;
        while (true)
        {
            _phase = State.Closing;
            string? refused;
            string folder;
            try
            {
                CloseConnection(window);
                using var held = JobSqlite.Open(priorFolder, SqliteOpenMode.ReadWrite);
                refused = new JobStore().SaveProperties(priorFolder, held, number, name, description, out folder);
            }
            catch (Exception error) when ((error is IOException
                or UnauthorizedAccessException
                or SqliteException
                or InvalidOperationException) && ExternalFault.Is(error))
            {
                var cause = error.Message ?? "";
                var choice = ExternalFault.Show(window, cause, ExternalFault.Escape.Cancel);
                var recovered = Restore(window, new JobStore(), priorPhase, priorFolder, cause);
                if (!string.Equals(recovered, cause, StringComparison.Ordinal))
                    ExternalFault.Show(window, cause, ExternalFault.Escape.Cancel, false);

                if (choice == ExternalFault.Choice.Retry && string.Equals(recovered, cause, StringComparison.Ordinal))
                    continue;

                return ExternalFault.Shown;
            }
            catch (Exception error) when (error is IOException
                or UnauthorizedAccessException
                or SqliteException
                or InvalidOperationException)
            {
                return Restore(window, new JobStore(), priorPhase, priorFolder, error.Message);
            }

            if (refused is not null)
                return Restore(window, new JobStore(), priorPhase, priorFolder, refused);

            _phase = State.Closed;
            _folder = "";
            return Open(window, folder);
        }
    }

    public void ShowPage(MainWindow window)
    {
        if (window is null)
            return;

        window.LoadPagePane();
    }

    public string? ShowPage(MainWindow window, string keptPageId)
    {
        if (window is null)
            return null;

        if (_phase != State.Open)
        {
            LastPage.ClearShown(window);
            return null;
        }

        while (true)
        {
            try
            {
                JobRecord header;
                var remains = false;
                using (var held = JobSqlite.Open(_folder, SqliteOpenMode.ReadOnly))
                {
                    header = new JobStore().ReadHeader(_folder, held);
                    remains = PageRemains(keptPageId, held);
                }

                if (remains)
                {
                    window.Title = LastPage.Title(header.Number, header.Name);
                    window.LoadPagePane(keptPageId);
                    return null;
                }

                var pageId = Show(window, new JobStore(), _folder);
                if (string.IsNullOrEmpty(pageId))
                    window.ClearShownPage();

                return null;
            }
            catch (Exception error) when (ExternalFault.Is(error))
            {
                if (ExternalFault.Show(window, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return ExternalFault.Shown;
            }
            catch (Exception error)
            {
                return error.Message;
            }
        }
    }

    private string? Restore(
        MainWindow window,
        JobStore store,
        State priorPhase,
        string priorFolder,
        string message)
    {
        try
        {
            new JobStore().Release(_handle);
        }
        catch (Exception releaseError)
        {
            _folder = "";
            _phase = State.Closed;
            return message + " " + releaseError.Message;
        }

        _folder = "";
        if (priorPhase != State.Open || priorFolder.Length == 0)
        {
            ClearUi(window);
            _phase = State.Closed;
            return message;
        }

        try
        {
            store.Open(_handle, priorFolder);
            _folder = priorFolder;
            SheetView.ClearOverlayCaches();
            SheetView.PopulateOverlayCaches(priorFolder);
            Show(window, store, priorFolder);
            _phase = State.Open;
            return message;
        }
        catch (Exception restoreError)
        {
            _folder = "";
            ClearUi(window);
            _phase = State.Closed;
            return message + " " + restoreError.Message;
        }
    }

    private static string Show(MainWindow window, JobStore store, string full)
    {
        JobRecord header;
        string shown;
        using (var held = JobSqlite.Open(full, SqliteOpenMode.ReadOnly))
        {
            header = store.ReadHeader(full, held);
            var pages = store.PageIds(held);
            string? stored = null;
            if (pages.Count > 0)
                stored = store.ReadState(held, LastPage.Key);

            shown = LastPage.Choose(pages, stored);
        }

        LastPage.Show(window, header.Number, header.Name, shown);
        return shown;
    }

    private static bool PageRemains(string pageId, SqliteConnection held)
    {
        if (string.IsNullOrEmpty(pageId))
            return false;

        foreach (var id in new JobStore().PageIds(held))
        {
            if (id == pageId)
                return true;
        }

        return false;
    }

    private void CloseConnection(MainWindow window)
    {
        window.Sheet.DropPageFiles();
        _folder = "";
        window.ClearPagePane();
        new JobStore().Release(_handle);
    }

    private void LeaveClosed(MainWindow window)
    {
        try
        {
            _folder = "";
            LastPage.ClearShown(window);
            SheetView.ClearOverlayCaches();
        }
        catch (Exception)
        {
        }

        _folder = "";
        _phase = State.Closed;
    }

    private static void ClearUi(MainWindow window)
    {
        try
        {
            LastPage.ClearShown(window);
            SheetView.ClearOverlayCaches();
        }
        catch (Exception)
        {
        }
    }
}
