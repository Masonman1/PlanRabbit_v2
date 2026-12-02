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

    public void SetFolder(string? folder)
    {
        _folder = folder ?? "";
    }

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
            MainWindow.DeleteNewFolder(folder);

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

    private static void Show(MainWindow window, JobStore store, string full)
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
