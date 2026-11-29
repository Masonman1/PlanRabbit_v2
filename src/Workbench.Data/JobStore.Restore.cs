using System.Globalization;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class JobStore
{
    public IReadOnlyList<JobRecord> ListDeleted()
    {
        var found = new List<JobRecord>();
        foreach (var storePath in VisibleStorePaths())
            found.AddRange(ReadDeleted(storePath));

        return found;
    }

    public string Restore(string jobFolder, Action releaseOpen)
    {
        return Restore(_openFolder, _held, jobFolder, releaseOpen);
    }

    public string Restore(string openFolder, SqliteConnection? held, string jobFolder, Action releaseOpen)
    {
        if (string.IsNullOrWhiteSpace(jobFolder))
            throw new ArgumentException("Job folder leaf is missing.");

        var source = Path.GetFullPath(jobFolder);
        if (!CanOpen(source))
            throw new ArgumentException("Incomplete job folder is refused.");

        var bin = Path.GetDirectoryName(source);
        if (string.IsNullOrEmpty(bin) || !string.Equals(Leaf(bin), "_deleted", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Job folder is not deleted.");

        var store = Path.GetDirectoryName(bin);
        if (string.IsNullOrEmpty(store))
            throw new ArgumentException("Job folder leaf is missing.");

        var registered = VisibleStore(store);
        var headers = Headers(held, openFolder, source);
        var current = Leaf(source);
        if (current.Length == 0)
            throw new ArgumentException("Job folder leaf is missing.");

        var stored = Leaf(headers[0].FolderPath ?? "");
        var leaf = OriginalLeaf(current, stored);
        if (leaf.Length == 0 || leaf == "." || leaf == "..")
            throw new ArgumentException("Job folder leaf is missing.");

        var target = Path.GetFullPath(Path.Combine(registered.Path, leaf));
        if (Taken(target))
            throw new ArgumentException("Destination already has that folder.");

        foreach (var header in headers)
        {
            if (NumberTaken(header.Number, source))
                throw new ArgumentException("Number is already used.");
        }

        var restoringOpen = openFolder.Length > 0 && PathsEqual(source, openFolder);
        if (restoringOpen)
        {
            releaseOpen();
            Release();
        }

        try
        {
            if (restoringOpen)
                SqliteConnection.ClearAllPools();

            MoveFolder(source, target);
        }
        catch
        {
            if (restoringOpen)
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
            if (restoringOpen)
                Restore(source);

            throw;
        }

        return target;
    }

    private static List<JobRecord> ReadDeleted(string storePath)
    {
        var found = new List<JobRecord>();
        if (string.IsNullOrWhiteSpace(storePath) || !Directory.Exists(storePath))
            return found;

        var bin = Path.Combine(storePath, "_deleted");
        if (!Directory.Exists(bin))
            return found;

        IEnumerable<string> children;
        try
        {
            children = Directory.EnumerateDirectories(bin, "*", SearchOption.TopDirectoryOnly).ToList();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return found;
        }

        foreach (var jobPath in children)
        {
            if (string.Equals(Leaf(jobPath), "_deleted", StringComparison.OrdinalIgnoreCase))
                continue;

            if (!CanOpen(jobPath))
                continue;

            try
            {
                foreach (var row in ReadJobs(jobPath))
                {
                    row.FolderPath = Path.GetFullPath(jobPath);
                    row.StorePath = storePath;
                    FillCreated(row);
                    found.Add(row);
                }
            }
            catch (Exception error) when (error is ArgumentException or NotSupportedException or PathTooLongException or IOException)
            {
            }
        }

        return found;
    }

    private static List<JobRecord> Headers(string folder)
    {
        return Headers(_held, _openFolder, folder);
    }

    private static List<JobRecord> Headers(SqliteConnection? held, string openFolder, string folder)
    {
        if (held is not null && openFolder.Length > 0 && PathsEqual(folder, openFolder))
        {
            var openRows = held.Query<JobRecord>(
                "SELECT Number, Name, Description, CreatedUtc, FolderPath FROM Job").ToList();
            if (openRows.Count == 0)
                throw new ArgumentException("Job header is missing.");

            return openRows;
        }

        var rows = ReadJobs(folder);
        if (rows.Count == 0)
            throw new ArgumentException("Job header is missing.");

        return rows;
    }

    private static string OriginalLeaf(string current, string stored)
    {
        if (stored.Length > 0
            && current.Length == stored.Length
            && current.StartsWith(stored, StringComparison.OrdinalIgnoreCase))
            return current;

        if (stored.Length > 0 && TryStripStamp(current, stored, out var stripped))
            return stripped;

        if (stored.Length == 0 && TryStripTrailingStamp(current, out stripped))
            return stripped;

        return current;
    }

    private static bool TryStripStamp(string current, string stored, out string stripped)
    {
        stripped = "";
        if (stored.Length == 0 || current.Length <= stored.Length + 1)
            return false;

        if (!current.StartsWith(stored, StringComparison.OrdinalIgnoreCase))
            return false;

        if (current[stored.Length] != ' ')
            return false;

        if (!IsDeletedStamp(current[(stored.Length + 1)..]))
            return false;

        stripped = current[..stored.Length];
        return true;
    }

    private static bool TryStripTrailingStamp(string current, out string stripped)
    {
        stripped = "";
        var split = current.LastIndexOf(' ');
        if (split <= 0)
            return false;

        if (!IsDeletedStamp(current[(split + 1)..]))
            return false;

        stripped = current[..split];
        return stripped.Length > 0;
    }

    private static bool IsDeletedStamp(string suffix)
    {
        const int stampLength = 19;
        if (suffix.Length == stampLength)
            return IsStampClock(suffix);

        if (suffix.Length < stampLength + 2 || suffix[stampLength] != '-')
            return false;

        if (!IsExtra(suffix[(stampLength + 1)..]))
            return false;

        return IsStampClock(suffix[..stampLength]);
    }

    private static bool IsExtra(string extra)
    {
        if (extra.Length is < 1 or > 2)
            return false;

        if (extra[0] == '0')
            return false;

        for (var i = 0; i < extra.Length; i++)
        {
            if (extra[i] < '0' || extra[i] > '9')
                return false;
        }

        return true;
    }

    private static bool IsStampClock(string stamp)
    {
        return DateTime.TryParseExact(
            stamp,
            "yyyyMMdd-HHmmss-fff",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out _);
    }
}
