using System.IO;
using Microsoft.Data.Sqlite;
using Workbench.Data;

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

    public JobStore.OpenJobHolder Handle => _handle;

    public string Folder => _folder;

    public string? ReopenLast(MainWindow window)
    {
        if (window is null)
            return "Open Job needs its owner window.";

        string path;
        try
        {
            path = new AppPreference().Read(AppPreference.LastJobKey).Value ?? "";
        }
        catch (InvalidOperationException error) when (error.Message == "Preference is missing.")
        {
            return null;
        }
        catch (Exception error)
        {
            return error.Message;
        }

        if (string.IsNullOrWhiteSpace(path) || !JobStore.IsComplete(path))
            return null;

        return Open(window, path, null);
    }

    public string? CreateAndOpen(MainWindow window, string folder)
    {
        if (window is null)
            return "Open Job needs its owner window.";

        var message = Open(window, folder, null);
        if (message is null)
            return null;

        if (_phase is State.Opening or State.Closing)
            return message;

        if (!string.IsNullOrWhiteSpace(folder) && !JobStore.PathsEqual(folder, _folder))
            MainWindow.FailNewJob(folder);

        return message;
    }

    public string? Open(MainWindow window, string path, Action<string>? opened = null)
    {
        if (window is null)
            return "Open Job needs its owner window.";

        if (_phase is State.Opening or State.Closing)
            return "A job is already changing.";

        var priorPhase = _phase;
        var priorFolder = _folder;
        _phase = State.Opening;

        string full;
        try
        {
            full = Path.GetFullPath(path);
        }
        catch (Exception error)
        {
            _phase = priorPhase;
            return error.Message;
        }

        var store = new JobStore();
        var switched = false;
        try
        {
            store.Open(_handle, full);
            switched = true;
            var same = priorFolder.Length > 0 && JobStore.PathsEqual(full, priorFolder);
            _folder = full;
            if (!same)
                SheetView.ClearOverlayCaches();

            SheetView.PopulateOverlayCaches(full);
            Show(window, store, full);
            opened?.Invoke(full);
            _phase = State.Open;
            return null;
        }
        catch (Exception error)
        {
            if (!switched)
            {
                _phase = priorPhase;
                return error.Message;
            }

            return Restore(window, store, priorPhase, priorFolder, error.Message);
        }
    }

    public string? Close(MainWindow window)
    {
        if (window is null)
            return "Open Job needs its owner window.";

        if (_phase == State.Closed)
            return null;

        if (_phase == State.Closing)
            return "A job is already changing.";

        _phase = State.Closing;
        try
        {
            new JobStore().Release(_handle);
            _folder = "";
            LastPage.ClearShown(window, "");
            SheetView.ClearOverlayCaches();
            _phase = State.Closed;
            return null;
        }
        catch (Exception error)
        {
            try
            {
                new JobStore().Release(_handle);
            }
            catch (Exception)
            {
            }

            _folder = "";
            _phase = State.Closed;
            return error.Message;
        }
    }

    public string? SoftDelete(MainWindow window, string jobFolder)
    {
        if (window is null)
            return "Open Job needs its owner window.";

        if (_phase is State.Opening or State.Closing)
            return "A job is already changing.";

        string source;
        try
        {
            source = Path.GetFullPath(jobFolder);
        }
        catch (Exception error)
        {
            return error.Message;
        }

        var priorPhase = _phase;
        var priorFolder = _folder;
        var deletingOpen = priorFolder.Length > 0 && JobStore.PathsEqual(source, priorFolder);
        if (deletingOpen)
            _phase = State.Closing;

        try
        {
            if (deletingOpen)
                CloseConnection(window);

            new JobStore().SoftDelete(priorFolder, source);
        }
        catch (Exception error)
        {
            if (!deletingOpen)
                return error.Message;

            return Restore(window, new JobStore(), priorPhase, priorFolder, error.Message);
        }

        if (!deletingOpen)
            return null;

        LeaveClosed(window);
        return null;
    }

    public string? Restore(MainWindow window, string jobFolder)
    {
        if (window is null)
            return "Open Job needs its owner window.";

        if (_phase is State.Opening or State.Closing)
            return "A job is already changing.";

        string source;
        try
        {
            source = Path.GetFullPath(jobFolder);
        }
        catch (Exception error)
        {
            return error.Message;
        }

        var priorPhase = _phase;
        var priorFolder = _folder;
        var restoringOpen = priorFolder.Length > 0 && JobStore.PathsEqual(source, priorFolder);
        if (restoringOpen)
            _phase = State.Closing;

        try
        {
            if (restoringOpen)
                CloseConnection(window);

            new JobStore().Restore(priorFolder, null, source);
        }
        catch (Exception error)
        {
            if (!restoringOpen)
                return error.Message;

            return Restore(window, new JobStore(), priorPhase, priorFolder, error.Message);
        }

        if (!restoringOpen)
            return null;

        LeaveClosed(window);
        return null;
    }

    public string? Move(MainWindow window, string jobFolder, string destinationStore)
    {
        if (window is null)
            return "Move Job needs its owner window.";

        if (_phase is State.Opening or State.Closing)
            return "A job is already changing.";

        string source;
        try
        {
            source = Path.GetFullPath(jobFolder);
        }
        catch (Exception error)
        {
            return error.Message;
        }

        var priorPhase = _phase;
        var priorFolder = _folder;
        var movingOpen = priorFolder.Length > 0 && JobStore.PathsEqual(source, priorFolder);
        if (movingOpen)
            _phase = State.Closing;

        string target;
        try
        {
            if (movingOpen)
                CloseConnection(window);

            target = new JobStore().MoveTo(priorFolder, source, destinationStore);
        }
        catch (Exception error)
        {
            if (!movingOpen)
                return error.Message;

            return Restore(window, new JobStore(), priorPhase, priorFolder, error.Message);
        }

        if (!movingOpen)
            return null;

        _phase = State.Closed;
        _folder = "";
        return Open(window, target, null);
    }

    public string? SaveProperties(MainWindow window, long number, string name, string description)
    {
        if (window is null)
            return "Job Properties needs its owner window.";

        if (_phase is State.Opening or State.Closing)
            return "A job is already changing.";

        if (_phase != State.Open || _folder.Length == 0)
            return "A job is not open.";

        var priorPhase = _phase;
        var priorFolder = _folder;
        _phase = State.Closing;
        string folder;
        try
        {
            CloseConnection(window);
            using var held = JobSqlite.Open(priorFolder, SqliteOpenMode.ReadWrite);
            folder = new JobStore().SaveProperties(priorFolder, held, number, name, description);
        }
        catch (Exception error)
        {
            return Restore(window, new JobStore(), priorPhase, priorFolder, error.Message);
        }

        _phase = State.Closed;
        _folder = "";
        return Open(window, folder, null);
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

        if (_folder.Length == 0)
        {
            LastPage.ClearShown(window, "");
            return null;
        }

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
                LastPage.SetShown(window, keptPageId);
                window.LoadPagePane(keptPageId);
                return null;
            }

            var pageId = Show(window, new JobStore(), _folder);
            if (string.IsNullOrEmpty(pageId))
                window.ClearShownPage();

            return null;
        }
        catch (Exception error)
        {
            return error.Message;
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
            try
            {
                new JobStore().Release(_handle);
            }
            catch (Exception)
            {
            }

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
            LastPage.ClearShown(window, "");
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
            LastPage.ClearShown(window, "");
            SheetView.ClearOverlayCaches();
        }
        catch (Exception)
        {
        }
    }
}
