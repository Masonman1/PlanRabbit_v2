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

    public string? Restore(string openFolder, SqliteConnection? held, string jobFolder)
    {
        if (!TryCanonical(jobFolder, out var source))
            throw new IOException("Job folder was not moved.");

        var bin = Path.GetDirectoryName(source) ?? "";
        var store = Path.GetDirectoryName(bin) ?? "";
        var registered = VisibleStore(store);
        if (registered is null)
            throw new IOException("Job folder was not moved.");

        var missing = Headers(held, openFolder, source, out var headers);
        if (missing is not null)
            return missing;

        var current = Leaf(source);
        var stored = Leaf(headers[0].FolderPath ?? "");
        var leaf = OriginalLeaf(current, stored);
        var target = Path.GetFullPath(Path.Combine(registered.Path, leaf));
        if (Taken(target))
            return "Destination already has that folder.";

        foreach (var header in headers)
        {
            if (NumberTaken(header.Number, source))
                return "Number is already used.";
        }

        if (openFolder.Length > 0 && PathsEqual(source, openFolder))
            SqliteConnection.ClearAllPools();

        MoveFolder(source, target);
        try
        {
            WriteFolderPath(target);
        }
        catch
        {
            TryMoveBack(target, source);
            throw;
        }

        return null;
    }

    private static List<JobRecord> ReadDeleted(string storePath)
    {
        var found = new List<JobRecord>();
        if (AppStore.FolderMissing(storePath))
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

            if (!TryCanonical(jobPath, out var canonical) || !CanOpen(canonical))
                continue;

            foreach (var row in ReadJobs(canonical))
            {
                row.FolderPath = canonical;
                row.StorePath = storePath;
                FillCreated(row);
                found.Add(row);
            }
        }

        return found;
    }

    private static string? Headers(
        SqliteConnection? held,
        string openFolder,
        string folder,
        out List<JobRecord> rows)
    {
        if (held is not null && openFolder.Length > 0 && PathsEqual(folder, openFolder))
        {
            rows = held.Query<JobRecord>(
                "SELECT Number, Name, Description, CreatedUtc, FolderPath FROM Job").ToList();
            if (rows.Count == 0)
                return "Job header is missing.";

            return null;
        }

        rows = ReadJobs(folder);
        if (rows.Count == 0)
            return "Job header is missing.";

        return null;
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
