using System.Globalization;
using Dapper;
using Microsoft.Data.Sqlite;
using Workbench.Domain;

namespace Workbench.Data;

public sealed class JobRecord
{
    public long Number { get; set; }

    public string Name { get; set; } = "";

    public string Description { get; set; } = "";

    public string CreatedUtc { get; set; } = "";

    public string FolderPath { get; set; } = "";

    public string StorePath { get; set; } = "";

    public string CreatedDisplay { get; set; } = "";
}

public partial class JobStore
{
    private static SqliteConnection? _held;

    private static string _openFolder = "";

    public static bool IsOpen => _held is not null;

    public static string OpenFolder => _openFolder;

    public static bool IsComplete(string? jobPath)
    {
        return !string.IsNullOrWhiteSpace(jobPath) && CanOpen(jobPath);
    }

    public void Open(string jobPath)
    {
        if (!IsComplete(jobPath))
            throw new ArgumentException("Incomplete job folder is refused.");

        var full = Path.GetFullPath(jobPath);
        var connection = Connect(full);
        try
        {
            RequireColumns(connection, null, "Job", "Number", "Name", "Description", "CreatedUtc", "FolderPath");

            var count = connection.ExecuteScalar<long>("SELECT COUNT(*) FROM Job");
            if (count == 0)
                throw new ArgumentException("Job header is missing.");
        }
        catch
        {
            connection.Dispose();
            throw;
        }

        Release();
        _held = connection;
        _openFolder = full;
    }

    public void Release()
    {
        var held = _held;
        _held = null;
        _openFolder = "";
        if (held is null)
            return;

        try
        {
            held.Dispose();
        }
        catch (Exception error) when (error is SqliteException or IOException)
        {
        }
    }

    public JobRecord ReadHeader()
    {
        if (_held is null || _openFolder.Length == 0)
            throw new InvalidOperationException("A job is not open.");

        var row = _held.QueryFirst<JobRecord>(
            "SELECT Number, Name, Description, CreatedUtc, FolderPath FROM Job");
        row.Name ??= "";
        row.Description ??= "";
        row.CreatedUtc ??= "";
        row.FolderPath = _openFolder;
        row.StorePath = Path.GetDirectoryName(_openFolder) ?? "";
        FillCreated(row);
        return row;
    }

    public IReadOnlyList<string> VisibleStorePaths()
    {
        var paths = new List<string>();
        foreach (var store in Stores())
        {
            if (string.IsNullOrWhiteSpace(store.Path) || IsHiddenCloud(store.Path))
                continue;

            if (paths.Any(path => PathsEqual(path, store.Path)))
                continue;

            paths.Add(store.Path);
        }

        return paths;
    }

    public IReadOnlyList<JobRecord> ListVisible()
    {
        var found = new List<JobRecord>();
        var seen = new List<string>();
        foreach (var store in Stores())
        {
            if (string.IsNullOrWhiteSpace(store.Path) || IsHiddenCloud(store.Path))
                continue;

            if (seen.Any(path => PathsEqual(path, store.Path)))
                continue;

            seen.Add(store.Path);
            found.AddRange(ReadStore(store.Path));
        }

        return found;
    }

    public bool NumberTaken(long number, string exceptFolder)
    {
        var seen = new List<string>();
        foreach (var store in Stores())
        {
            if (string.IsNullOrWhiteSpace(store.Path))
                continue;

            if (seen.Any(path => PathsEqual(path, store.Path)))
                continue;

            seen.Add(store.Path);
            foreach (var row in ReadStore(store.Path))
            {
                if (row.Number != number)
                    continue;

                if (exceptFolder.Length > 0 && PathsEqual(row.FolderPath, exceptFolder))
                    continue;

                return true;
            }
        }

        return false;
    }

    public static IReadOnlyList<JobRecord> ApplyFilter(
        IReadOnlyList<JobRecord> rows,
        string? storePath,
        DateTime? createdFrom,
        DateTime? createdTo,
        string? text)
    {
        var matched = new List<JobRecord>();
        if (rows is null)
            return matched;

        var query = text?.Trim() ?? "";
        foreach (var row in rows)
        {
            if (row is null)
                continue;

            if (!string.IsNullOrWhiteSpace(storePath) && !PathsEqual(row.StorePath, storePath))
                continue;

            if (createdFrom is not null || createdTo is not null)
            {
                if (!TryLocalDay(row.CreatedUtc, out var day))
                    continue;

                if (createdFrom is not null && day < createdFrom.Value.Date)
                    continue;

                if (createdTo is not null && day > createdTo.Value.Date)
                    continue;
            }

            if (query.Length > 0)
            {
                var name = row.Name ?? "";
                var number = row.Number.ToString(CultureInfo.InvariantCulture);
                if (!name.Contains(query, StringComparison.OrdinalIgnoreCase)
                    && !number.Contains(query, StringComparison.Ordinal))
                    continue;
            }

            matched.Add(row);
        }

        matched.Sort(CompareRows);
        return matched;
    }

    public IReadOnlyList<string> PageIds()
    {
        if (_held is null)
            throw new InvalidOperationException("A job is not open.");

        RequireColumns(
            _held,
            null,
            "Page",
            "Id",
            "SortOrder",
            "Title",
            "FilePath",
            "Dpi",
            "SourcePath",
            "SourcePageIndex",
            "PixelWidth",
            "PixelHeight",
            "Photometric",
            "Rotation",
            "WidthInches",
            "HeightInches",
            "LevelDegrees");

        return _held.Query<string>("SELECT Id FROM Page ORDER BY SortOrder, Id").ToList();
    }

    internal static void WriteHeader(
        SqliteConnection connection,
        long number,
        string name,
        string description,
        string folderPath)
    {
        var exists = connection.ExecuteScalar<long>("SELECT COUNT(*) FROM Job");
        if (exists == 0)
            throw new InvalidOperationException("Job header was not stored.");

        var absolute = Path.GetFullPath(folderPath);
        connection.Execute(
            """
            UPDATE Job
            SET Number = @Number,
                Name = @Name,
                Description = @Description,
                FolderPath = @FolderPath
            """,
            new
            {
                Number = number,
                Name = name,
                Description = description,
                FolderPath = absolute
            });

        var stored = connection.QueryFirst<JobRecord>(
            "SELECT Number, Name, Description, CreatedUtc, FolderPath FROM Job");
        if (stored.Number != number
            || stored.Name != name
            || stored.Description != description
            || !string.Equals(stored.FolderPath, absolute, StringComparison.Ordinal))
            throw new InvalidOperationException("Job header was not stored.");
    }

    private List<Store> Stores()
    {
        return new AppStore(_catalog).List().ToList();
    }

    private static List<JobRecord> ReadStore(string storePath)
    {
        var found = new List<JobRecord>();
        if (!Directory.Exists(storePath))
            return found;

        IEnumerable<string> children;
        try
        {
            children = Directory.EnumerateDirectories(storePath, "*", SearchOption.TopDirectoryOnly).ToList();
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

    private static List<JobRecord> ReadJobs(string jobPath)
    {
        var rows = new List<JobRecord>();
        try
        {
            using var connection = Connect(jobPath, write: false);
            RequireColumns(connection, null, "Job", "Number", "Name", "Description", "CreatedUtc", "FolderPath");

            foreach (var row in connection.Query<JobRecord>(
                "SELECT Number, Name, Description, CreatedUtc, FolderPath FROM Job"))
            {
                row.Name ??= "";
                row.Description ??= "";
                row.CreatedUtc ??= "";
                rows.Add(row);
            }
        }
        catch (Exception error) when (error is SqliteException or IOException or UnauthorizedAccessException)
        {
        }

        return rows;
    }

    private static void FillCreated(JobRecord row)
    {
        if (TryLocal(row.CreatedUtc, out var local))
        {
            row.CreatedDisplay = local.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            return;
        }

        row.CreatedDisplay = row.CreatedUtc ?? "";
    }

    private static bool TryLocalDay(string? createdUtc, out DateTime day)
    {
        day = default;
        if (!TryLocal(createdUtc, out var local))
            return false;

        day = local.Date;
        return true;
    }

    private static bool TryLocal(string? createdUtc, out DateTime local)
    {
        local = default;
        if (string.IsNullOrWhiteSpace(createdUtc))
            return false;

        if (!DateTime.TryParseExact(
                createdUtc,
                "u",
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out var parsed)
            && !DateTime.TryParseExact(
                createdUtc,
                "yyyy-MM-dd HH:mm:ss'Z'",
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out parsed))
            return false;

        if (parsed.Kind == DateTimeKind.Unspecified)
            parsed = DateTime.SpecifyKind(parsed, DateTimeKind.Utc);

        local = parsed.ToLocalTime();
        return true;
    }

    private static int CompareRows(JobRecord left, JobRecord right)
    {
        var byNumber = right.Number.CompareTo(left.Number);
        if (byNumber != 0)
            return byNumber;

        return string.Compare(left.Name ?? "", right.Name ?? "", StringComparison.Ordinal);
    }

    private static SqliteConnection Connect(string jobFolder, bool write = true)
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(jobFolder, "project.sqlite"),
            Mode = write ? SqliteOpenMode.ReadWrite : SqliteOpenMode.ReadOnly,
            ForeignKeys = true,
            Pooling = false,
            DefaultTimeout = 1
        };
        var connection = new SqliteConnection(builder.ConnectionString);
        connection.Open();
        return connection;
    }

    private static void RequireColumns(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        string table,
        params string[] columns)
    {
        if (!JobSqlite.TableExists(connection, transaction, table))
            throw new InvalidOperationException(table + " is missing.");

        foreach (var column in columns)
        {
            var present = connection.ExecuteScalar<long>(
                "SELECT COUNT(*) FROM pragma_table_info('" + table + "') WHERE name = '" + column + "'",
                transaction: transaction);
            if (present == 0)
                throw new InvalidOperationException(table + " is missing " + column + ".");
        }
    }
}
