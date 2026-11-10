using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class JobNumber
{
    public const int First = 1000;

    private readonly AppCatalog _catalog;

    public JobNumber(AppCatalog catalog)
    {
        _catalog = catalog;
    }

    public JobNumber()
        : this(new AppCatalog())
    {
    }

    public int Next()
    {
        long highest = 0;
        foreach (var store in new AppStore(_catalog).List())
        {
            foreach (var number in StoredNumbers(store.Path))
            {
                if (number <= 0)
                    continue;

                if (number > highest)
                    highest = number;
            }
        }

        if (highest == 0)
            return First;

        return (int)(highest + 1);
    }

    private static IEnumerable<long> StoredNumbers(string storePath)
    {
        if (!Directory.Exists(storePath))
            yield break;

        foreach (var jobPath in Directory.EnumerateDirectories(storePath, "*", SearchOption.TopDirectoryOnly))
        {
            if (!IsJob(jobPath))
                continue;

            foreach (var number in ReadStoredNumbers(Path.Combine(jobPath, "project.sqlite")))
                yield return number;
        }
    }

    private static bool IsJob(string jobPath)
    {
        return File.Exists(Path.Combine(jobPath, "project.sqlite"))
            && Directory.Exists(Path.Combine(jobPath, "plans"))
            && Directory.Exists(Path.Combine(jobPath, "pages"));
    }

    private static List<long> ReadStoredNumbers(string databasePath)
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        };
        using var connection = new SqliteConnection(builder.ConnectionString);
        connection.Open();
        RequireJob(connection);

        var found = new List<long>();
        foreach (var number in connection.Query<long?>("SELECT Number FROM Job"))
        {
            if (number is long value)
                found.Add(value);
        }

        return found;
    }

    private static void RequireJob(SqliteConnection connection)
    {
        if (!JobSqlite.TableExists(connection, "Job"))
            throw new InvalidOperationException("Job is missing.");

        foreach (var column in new[] { "Number", "Name", "Description", "CreatedUtc", "FolderPath" })
        {
            var present = connection.ExecuteScalar<long>(
                "SELECT COUNT(*) FROM pragma_table_info('Job') WHERE name = '" + column + "'");
            if (present == 0)
                throw new InvalidOperationException("Job is missing " + column + ".");
        }
    }
}
