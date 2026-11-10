using System.Globalization;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public static class JobFolder
{
    public static string Create(string storePath, int number, string name)
    {
        if (string.IsNullOrWhiteSpace(storePath))
            throw new ArgumentException("Store path is blank.");

        var folder = Path.GetFullPath(Path.Combine(
            storePath,
            FileNameSanitizer.FolderLeaf(number, name)));
        Directory.CreateDirectory(Path.Combine(folder, "plans"));
        Directory.CreateDirectory(Path.Combine(folder, "pages"));
        Directory.CreateDirectory(Path.Combine(folder, "stamps"));
        Directory.CreateDirectory(Path.Combine(folder, "exports"));
        WriteJob(folder, number, name ?? "");
        return folder;
    }

    public static void Open(string jobPath)
    {
        if (string.IsNullOrWhiteSpace(jobPath) || !JobStore.CanOpen(jobPath))
            throw new ArgumentException("Incomplete job folder is refused.");
    }

    private static void WriteJob(string folder, int number, string name)
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(folder, "project.sqlite"),
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true,
            Pooling = false,
            DefaultTimeout = 1
        };
        using var connection = new SqliteConnection(builder.ConnectionString);
        connection.Open();
        if (!JobSqlite.TableExists(connection, "Job"))
        {
            connection.Execute(
                """
                CREATE TABLE Job (
                    Number INTEGER NOT NULL PRIMARY KEY,
                    Name TEXT NOT NULL,
                    Description TEXT NOT NULL,
                    CreatedUtc TEXT NOT NULL,
                    FolderPath TEXT NOT NULL
                )
                """);
        }
        else
        {
            RequireJobColumns(connection);
        }

        connection.Execute(
            """
            INSERT INTO Job (Number, Name, Description, CreatedUtc, FolderPath)
            VALUES (@Number, @Name, @Description, @CreatedUtc, @FolderPath)
            """,
            new
            {
                Number = number,
                Name = name,
                Description = "",
                CreatedUtc = DateTime.UtcNow.ToString("u", CultureInfo.InvariantCulture),
                FolderPath = folder
            });
    }

    private static void RequireJobColumns(SqliteConnection connection)
    {
        foreach (var column in new[] { "Number", "Name", "Description", "CreatedUtc", "FolderPath" })
        {
            var present = connection.ExecuteScalar<long>(
                "SELECT COUNT(*) FROM pragma_table_info('Job') WHERE name = '" + column + "'");
            if (present == 0)
                throw new InvalidOperationException("Job is missing " + column + ".");
        }
    }
}
