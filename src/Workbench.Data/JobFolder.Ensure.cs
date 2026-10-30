using System.Globalization;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public static class JobFolder
{
    public static string Ensure(string storePath, int number, string name)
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
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS Job (
                Number INTEGER NOT NULL PRIMARY KEY,
                Name TEXT NOT NULL,
                Description TEXT NOT NULL,
                CreatedUtc TEXT NOT NULL,
                FolderPath TEXT NOT NULL
            )
            """);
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
}
