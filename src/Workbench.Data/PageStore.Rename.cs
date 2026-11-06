using System.Globalization;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public sealed class PageRenameRow
{
    public string Id { get; set; } = "";

    public long SortOrder { get; set; }

    public string Title { get; set; } = "";

    public string FilePath { get; set; } = "";

    public int PixelWidth { get; set; }

    public int PixelHeight { get; set; }
}

public partial class PageStore
{
    public IReadOnlyList<PageRenameRow> List()
    {
        using var connection = OpenRename();
        using var transaction = connection.BeginTransaction();
        if (!JobSqlite.TableExists(connection, transaction, "Page"))
        {
            transaction.Commit();
            return new List<PageRenameRow>();
        }

        var rows = connection.Query<PageRenameRow>(
            """
            SELECT Id,
                   SortOrder,
                   IFNULL(Title, '') AS Title,
                   IFNULL(FilePath, '') AS FilePath,
                   PixelWidth,
                   PixelHeight
            FROM Page
            ORDER BY SortOrder, Id
            """,
            transaction: transaction).AsList();
        transaction.Commit();
        return rows;
    }

    // The TIFF under pages/ and its .raw sidecar move only when the sanitized title stem changes.
    public PageRenameRow Rename(string? pageId, string? title)
    {
        var id = RequiredPage(pageId);
        var storedTitle = RequiredTitle(title);
        var folder = JobStore.OpenFolder;
        using var connection = OpenRename();
        using var transaction = connection.BeginTransaction();
        if (!JobSqlite.TableExists(connection, transaction, "Page"))
            throw new InvalidOperationException("Page is not stored.");

        var row = connection.QuerySingleOrDefault<PageRenameRow>(
            """
            SELECT Id,
                   SortOrder,
                   IFNULL(Title, '') AS Title,
                   IFNULL(FilePath, '') AS FilePath,
                   PixelWidth,
                   PixelHeight
            FROM Page
            WHERE Id = @id
            """,
            new { id },
            transaction);
        if (row is null || row.Id.Length == 0)
            throw new InvalidOperationException("Page is not stored.");

        var filePath = row.FilePath ?? "";
        string? moveFrom = null;
        string? moveTo = null;
        if (StemChanged(row.Title, storedTitle)
            && TryTiffUnderPages(folder, filePath, out var currentFull)
            && File.Exists(currentFull)
            && TryRenameTarget(connection, transaction, folder, id, currentFull, storedTitle, out var target, out var relative)
            && !SameText(currentFull, target))
        {
            moveFrom = currentFull;
            moveTo = target;
            filePath = relative;
        }

        var updated = connection.Execute(
            """
            UPDATE Page
            SET Title = @storedTitle,
                FilePath = @filePath
            WHERE Id = @id
            """,
            new { storedTitle, filePath, id },
            transaction);
        if (updated != 1)
            throw new InvalidOperationException("Page was not stored.");

        if (moveFrom is not null && moveTo is not null)
        {
            MoveFile(moveFrom, moveTo);
            try
            {
                MoveRawPalette(moveFrom, moveTo);
            }
            catch
            {
                if (File.Exists(moveTo) && !File.Exists(moveFrom))
                    MoveFile(moveTo, moveFrom);

                throw;
            }
        }

        try
        {
            transaction.Commit();
        }
        catch
        {
            if (moveFrom is not null && moveTo is not null && File.Exists(moveTo) && !File.Exists(moveFrom))
            {
                MoveRawPalette(moveTo, moveFrom);
                MoveFile(moveTo, moveFrom);
            }

            throw;
        }

        row.Title = storedTitle;
        row.FilePath = filePath;
        return row;
    }

    private static bool TryRenameTarget(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string jobFolder,
        string pageId,
        string currentFull,
        string storedTitle,
        out string target,
        out string relative)
    {
        target = "";
        relative = "";
        var directory = Path.GetDirectoryName(currentFull);
        if (string.IsNullOrEmpty(directory))
            return false;

        var stem = FileNameSanitizer.Sanitize(storedTitle);
        var extension = Path.GetExtension(currentFull);
        var taken = OtherPaths(connection, transaction, jobFolder, pageId);
        target = NextPath(directory, stem, extension, currentFull, taken);
        relative = RelativeUnderJob(jobFolder, target);
        return true;
    }

    private static string NextPath(
        string directory,
        string stem,
        string extension,
        string currentFull,
        HashSet<string> taken)
    {
        var plain = Path.Combine(directory, stem + extension);
        if (Free(plain, currentFull, taken))
            return plain;

        for (var suffix = 2; suffix < 100000; suffix++)
        {
            var candidate = Path.Combine(
                directory,
                stem + "_" + suffix.ToString(CultureInfo.InvariantCulture) + extension);
            if (Free(candidate, currentFull, taken))
                return candidate;
        }

        throw new InvalidOperationException("TIFF name is not available.");
    }

    private static bool Free(string candidate, string currentFull, HashSet<string> taken)
    {
        if (SameFile(candidate, currentFull))
            return !taken.Contains(Path.GetFullPath(currentFull));

        if (File.Exists(candidate))
            return false;

        try
        {
            return !taken.Contains(Path.GetFullPath(candidate));
        }
        catch (Exception error) when (error is ArgumentException or NotSupportedException or PathTooLongException or IOException)
        {
            return false;
        }
    }

    private static HashSet<string> OtherPaths(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string jobFolder,
        string pageId)
    {
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var rows = connection.Query<PathRow>(
            "SELECT Id, IFNULL(FilePath, '') AS FilePath FROM Page",
            transaction: transaction);
        foreach (var row in rows)
        {
            if (row.Id == pageId || string.IsNullOrWhiteSpace(row.FilePath))
                continue;

            if (TryFull(jobFolder, row.FilePath, out var full))
                taken.Add(full);
        }

        return taken;
    }

    private static void MoveFile(string from, string to)
    {
        if (SameText(from, to))
            return;

        if (SameFile(from, to))
        {
            var directory = Path.GetDirectoryName(from) ?? "";
            var temp = Path.Combine(directory, Guid.NewGuid().ToString("N") + Path.GetExtension(from));
            File.Move(from, temp);
            try
            {
                File.Move(temp, to);
            }
            catch
            {
                if (File.Exists(temp) && !File.Exists(from))
                    File.Move(temp, from);

                throw;
            }

            return;
        }

        File.Move(from, to);
    }

    private static void MoveRawPalette(string tiffFrom, string tiffTo)
    {
        var from = Ingest.RawPalettePath(tiffFrom);
        var to = Ingest.RawPalettePath(tiffTo);
        if (!File.Exists(from))
            return;

        MoveFile(from, to);
    }

    private static bool StemChanged(string oldTitle, string newTitle)
    {
        return !string.Equals(
            FileNameSanitizer.Sanitize(oldTitle ?? ""),
            FileNameSanitizer.Sanitize(newTitle ?? ""),
            StringComparison.Ordinal);
    }

    private static string RequiredPage(string? pageId)
    {
        var id = pageId?.Trim() ?? "";
        if (id.Length == 0)
            throw new ArgumentException("A page is required.");

        return id;
    }

    private static string RequiredTitle(string? title)
    {
        var stored = title?.Trim() ?? "";
        if (stored.Length == 0)
            throw new ArgumentException("Blank title is refused.");

        return stored;
    }

    private static bool TryTiffUnderPages(string jobFolder, string filePath, out string fullPath)
    {
        fullPath = "";
        if (!TryFull(jobFolder, filePath, out var candidate))
            return false;

        try
        {
            var pagesRoot = Path.GetFullPath(Path.Combine(jobFolder, "pages"));
            var prefix = pagesRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
            if (!candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return false;

            var extension = Path.GetExtension(candidate);
            if (!extension.Equals(".tif", StringComparison.OrdinalIgnoreCase)
                && !extension.Equals(".tiff", StringComparison.OrdinalIgnoreCase))
                return false;

            if (Directory.Exists(candidate))
                return false;

            fullPath = candidate;
            return true;
        }
        catch (Exception error) when (error is ArgumentException or NotSupportedException or PathTooLongException or IOException)
        {
            return false;
        }
    }

    private static bool TryFull(string jobFolder, string filePath, out string fullPath)
    {
        fullPath = "";
        if (string.IsNullOrWhiteSpace(jobFolder) || string.IsNullOrWhiteSpace(filePath))
            return false;

        try
        {
            fullPath = Path.IsPathRooted(filePath)
                ? Path.GetFullPath(filePath)
                : Path.GetFullPath(Path.Combine(jobFolder, filePath));
            return true;
        }
        catch (Exception error) when (error is ArgumentException or NotSupportedException or PathTooLongException or IOException)
        {
            return false;
        }
    }

    private static string RelativeUnderJob(string jobFolder, string fullPath)
    {
        var root = Path.GetFullPath(jobFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        if (fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            return fullPath.Substring(root.Length);

        return fullPath;
    }

    private static bool SameFile(string left, string right)
    {
        try
        {
            return string.Equals(Path.GetFullPath(left), Path.GetFullPath(right), StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception error) when (error is ArgumentException or NotSupportedException or PathTooLongException or IOException)
        {
            return false;
        }
    }

    private static bool SameText(string left, string right)
    {
        return string.Equals(left, right, StringComparison.Ordinal);
    }

    private static SqliteConnection OpenRename()
    {
        if (!JobStore.IsOpen || string.IsNullOrEmpty(JobStore.OpenFolder))
            throw new InvalidOperationException("A job is not open.");

        var folder = JobStore.OpenFolder;
        if (!JobStore.IsComplete(folder))
            throw new ArgumentException("Incomplete job folder is refused.");

        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(folder, "project.sqlite"),
            Mode = SqliteOpenMode.ReadWrite,
            ForeignKeys = true,
            Pooling = false,
            DefaultTimeout = 1
        };
        var connection = new SqliteConnection(builder.ConnectionString);
        connection.Open();
        return connection;
    }

    private sealed class PathRow
    {
        public string Id { get; set; } = "";

        public string FilePath { get; set; } = "";
    }
}
