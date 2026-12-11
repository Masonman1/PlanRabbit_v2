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
        if (source is null)
            return Array.Empty<JobRecord>();

        var jobs = ReadStore(source.Path);
        if (string.IsNullOrWhiteSpace(destinationStore))
        {
            jobs.Sort(CompareRows);
            return jobs;
        }

        var destination = VisibleStore(destinationStore);
        if (destination is null)
            return Array.Empty<JobRecord>();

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

    public string? MoveTo(string openFolder, string jobFolder, string destinationStore, out string target)
    {
        target = "";
        if (!TryCanonical(jobFolder, out var source) || !TryCanonical(destinationStore, out var destination))
            throw new IOException("Job folder was not moved.");

        var parent = Path.GetDirectoryName(source) ?? "";
        if (parent.Length > 0 && PathsEqual(destination, parent))
            return "The destination cannot be the source.";

        var leaf = Leaf(source);
        var stored = Path.GetFullPath(Path.Combine(destination, leaf));
        if (Directory.Exists(stored) || File.Exists(stored))
            return "Destination already has that folder.";

        if (openFolder.Length > 0 && PathsEqual(source, openFolder))
            SqliteConnection.ClearAllPools();

        MoveFolder(source, stored);
        try
        {
            WriteFolderPath(stored);
        }
        catch
        {
            TryMoveBack(stored, source);
            throw;
        }

        target = stored;
        return null;
    }

    private Store? VisibleStore(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return null;

        var match = Stores().FirstOrDefault(store =>
            !string.IsNullOrWhiteSpace(store.Path) && PathsEqual(store.Path, path));
        if (match is null || string.IsNullOrWhiteSpace(match.Path))
            return null;

        if (IsHiddenCloud(match.Path))
            return null;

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

    private static string? Relocate(string source, string target)
    {
        if (string.Equals(source, target, StringComparison.Ordinal))
            return null;

        if (!PathsEqual(source, target))
        {
            MoveFolder(source, target);
            return null;
        }

        var parent = Path.GetDirectoryName(target) ?? "";
        var temp = Path.Combine(parent, Leaf(target) + ".__rename");
        if (Directory.Exists(temp) || File.Exists(temp))
            return "Destination already has that folder.";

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

        return null;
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
