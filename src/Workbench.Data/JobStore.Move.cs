using Dapper;
using Microsoft.Data.Sqlite;
using Workbench.Domain;

namespace Workbench.Data;

public partial class JobStore
{
    public IReadOnlyList<Store> MoveStores()
    {
        var offered = new List<Store>();
        foreach (var store in Stores())
        {
            if (string.IsNullOrWhiteSpace(store.Path) || IsHiddenCloud(store.Path))
                continue;

            if (offered.Any(item => PathsEqual(item.Path, store.Path)))
                continue;

            offered.Add(store);
        }

        return offered;
    }

    public IReadOnlyList<JobRecord> MoveJobs(string sourceStore, string destinationStore)
    {
        var source = VisibleStore(sourceStore);
        var jobs = ReadStore(source.Path);
        if (string.IsNullOrWhiteSpace(destinationStore))
        {
            jobs.Sort(CompareRows);
            return jobs;
        }

        var destination = VisibleStore(destinationStore);
        if (PathsEqual(source.Path, destination.Path))
            throw new ArgumentException("The destination cannot be the source.");

        var there = ReadStore(destination.Path);
        var listed = new List<JobRecord>();
        foreach (var job in jobs)
        {
            if (AlreadyThere(job, there))
                continue;

            listed.Add(job);
        }

        listed.Sort(CompareRows);
        return listed;
    }

    public string MoveTo(string jobFolder, string destinationStore, Action releaseOpen)
    {
        if (string.IsNullOrWhiteSpace(jobFolder))
            throw new ArgumentException("Job folder leaf is missing.");

        var destination = VisibleStore(destinationStore);
        if (!Directory.Exists(destination.Path))
            throw new ArgumentException("Path does not exist.");

        var source = Path.GetFullPath(jobFolder);
        if (!CanOpen(source))
            throw new ArgumentException("Incomplete job folder is refused.");

        var parent = Path.GetDirectoryName(source) ?? "";
        if (parent.Length > 0 && PathsEqual(destination.Path, parent))
            throw new ArgumentException("The destination cannot be the source.");

        var leaf = Leaf(source);
        if (leaf.Length == 0)
            throw new ArgumentException("Job folder leaf is missing.");

        var target = Path.GetFullPath(Path.Combine(destination.Path, leaf));
        if (Directory.Exists(target) || File.Exists(target))
            throw new ArgumentException("Destination already has that folder.");

        var movingOpen = OpenFolder.Length > 0 && PathsEqual(source, OpenFolder);
        if (movingOpen)
        {
            releaseOpen();
            Release();
        }

        try
        {
            if (movingOpen)
                SqliteConnection.ClearAllPools();

            MoveFolder(source, target);
        }
        catch
        {
            if (movingOpen)
                Restore(source);

            throw;
        }

        try
        {
            WriteFolderPath(target);
        }
        catch
        {
            TryMoveBack(target, source);
            if (movingOpen)
                Restore(source);

            throw;
        }

        return target;
    }

    private Store VisibleStore(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("A store is required.");

        var match = Stores().FirstOrDefault(store =>
            !string.IsNullOrWhiteSpace(store.Path) && PathsEqual(store.Path, path));
        if (match is null || string.IsNullOrWhiteSpace(match.Path))
            throw new ArgumentException("Path is not in the store list.");

        if (IsHiddenCloud(match.Path))
            throw new ArgumentException("Cloud-sync path is refused.");

        return match;
    }

    private static bool AlreadyThere(JobRecord job, List<JobRecord> destinationJobs)
    {
        var leaf = Leaf(job.FolderPath ?? "");
        foreach (var other in destinationJobs)
        {
            if (other.Number == job.Number)
                return true;

            if (leaf.Length == 0)
                continue;

            var otherLeaf = Leaf(other.FolderPath ?? "");
            if (otherLeaf.Length == 0)
                continue;

            if (string.Equals(leaf, otherLeaf, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    public string SaveProperties(long number, string name, string description)
    {
        if (!IsOpen || _held is null || _openFolder.Length == 0)
            throw new InvalidOperationException("A job is not open.");

        name = name?.Trim() ?? "";
        description ??= "";
        if (name.Length == 0)
            throw new ArgumentException("A name is required.");

        if (number <= 0)
            throw new ArgumentException("Number must be greater than zero.");

        if (number > int.MaxValue)
            throw new ArgumentException("Number is too large.");

        if (NumberTaken(number, _openFolder))
            throw new ArgumentException("Number is already used.");

        var header = ReadHeader();
        var source = _openFolder;
        var leaf = FileNameSanitizer.FolderLeaf((int)number, name);
        var numberChanged = number != header.Number;
        var nameChanged = !string.Equals(name, header.Name, StringComparison.Ordinal);
        var rename = (numberChanged || nameChanged) && !string.Equals(Leaf(source), leaf, StringComparison.Ordinal);
        if (!rename)
        {
            WriteHeader(_held, number, name, description, source);
            return source;
        }

        var parent = Path.GetDirectoryName(source);
        if (string.IsNullOrEmpty(parent))
            throw new ArgumentException("Job folder leaf is missing.");

        var target = Path.GetFullPath(Path.Combine(parent, leaf));
        if (!PathsEqual(target, source) && (Directory.Exists(target) || File.Exists(target)))
            throw new ArgumentException("Destination already has that folder.");

        Release();
        try
        {
            Relocate(source, target);
        }
        catch
        {
            Restore(source);
            throw;
        }

        try
        {
            WriteHeaderFile(target, number, name, description, target);
        }
        catch
        {
            TryRelocateBack(target, source);
            Restore(source);
            throw;
        }

        return target;
    }

    private void Restore(string folder)
    {
        try
        {
            if (CanOpen(folder))
                Open(folder);
        }
        catch (Exception)
        {
        }
    }

    private static void WriteHeaderFile(string folder, long number, string name, string description, string folderPath)
    {
        Exception? last = null;
        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                using var connection = Connect(folder);
                WriteHeader(connection, number, name, description, folderPath);
                return;
            }
            catch (InvalidOperationException)
            {
                throw;
            }
            catch (Exception error) when (error is SqliteException or IOException or UnauthorizedAccessException)
            {
                last = error;
                Thread.Sleep(100);
            }
        }

        throw last ?? new IOException("Job header was not stored.");
    }

    private static void WriteFolderPath(string folder)
    {
        var absolute = Path.GetFullPath(folder);
        Exception? last = null;
        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                using var connection = Connect(folder);
                var exists = connection.ExecuteScalar<long>("SELECT COUNT(*) FROM Job");
                if (exists == 0)
                    throw new InvalidOperationException("FolderPath was not stored.");

                connection.Execute(
                    "UPDATE Job SET FolderPath = @FolderPath",
                    new { FolderPath = absolute });
                var stored = connection.ExecuteScalar<string>("SELECT FolderPath FROM Job");
                if (!string.Equals(stored, absolute, StringComparison.Ordinal))
                    throw new InvalidOperationException("FolderPath was not stored.");

                return;
            }
            catch (InvalidOperationException)
            {
                throw;
            }
            catch (Exception error) when (error is SqliteException or IOException or UnauthorizedAccessException)
            {
                last = error;
                Thread.Sleep(100);
            }
        }

        throw last ?? new IOException("FolderPath was not stored.");
    }

    private static void Relocate(string source, string target)
    {
        if (string.Equals(source, target, StringComparison.Ordinal))
            return;

        if (!PathsEqual(source, target))
        {
            MoveFolder(source, target);
            return;
        }

        var parent = Path.GetDirectoryName(target) ?? "";
        var temp = Path.Combine(parent, Leaf(target) + ".__rename");
        if (Directory.Exists(temp) || File.Exists(temp))
            throw new IOException("Destination already has that folder.");

        MoveFolder(source, temp);
        try
        {
            MoveFolder(temp, target);
        }
        catch
        {
            TryMoveBack(temp, source);
            throw;
        }
    }

    private static void TryRelocateBack(string from, string to)
    {
        try
        {
            if (!Directory.Exists(to))
                Relocate(from, to);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static void TryMoveBack(string from, string to)
    {
        try
        {
            if (Directory.Exists(from) && !Directory.Exists(to))
                MoveFolder(from, to);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static void MoveFolder(string source, string destination)
    {
        Exception? last = null;
        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                Directory.Move(source, destination);
                return;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                last = error;
                GC.Collect();
                GC.WaitForPendingFinalizers();
                Thread.Sleep(100);
            }
        }

        throw last ?? new IOException("Job folder was not moved.");
    }

    private static string Leaf(string folder)
    {
        return Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
    }
}
