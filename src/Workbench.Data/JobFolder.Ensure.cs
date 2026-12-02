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
        using var connection = JobSqlite.Open(folder, SqliteOpenMode.ReadWriteCreate);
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

        if (!JobSqlite.TableExists(connection, "JobBag"))
        {
            connection.Execute(
                """
                CREATE TABLE JobBag (
                    Key TEXT NOT NULL PRIMARY KEY,
                    Value TEXT NOT NULL
                )
                """);
        }

        if (!JobSqlite.TableExists(connection, "JobPrice"))
        {
            connection.Execute(
                """
                CREATE TABLE JobPrice (
                    Key TEXT NOT NULL,
                    Value TEXT NOT NULL,
                    PRIMARY KEY (Key)
                )
                """);
        }

        CreatePreGeometry(connection);
    }

    private static void CreatePreGeometry(SqliteConnection connection)
    {
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS Page (
                Id TEXT NOT NULL PRIMARY KEY,
                SortOrder INTEGER NOT NULL,
                Title TEXT NOT NULL,
                FilePath TEXT NOT NULL,
                Dpi INTEGER NOT NULL,
                SourcePath TEXT NOT NULL,
                SourcePageIndex INTEGER NOT NULL,
                PixelWidth INTEGER NOT NULL,
                PixelHeight INTEGER NOT NULL,
                Photometric TEXT NOT NULL,
                Rotation INTEGER NOT NULL,
                WidthInches REAL NOT NULL,
                HeightInches REAL NOT NULL,
                LevelDegrees REAL NOT NULL DEFAULT 0
            )
            """);
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS PageScale (
                PageId TEXT NOT NULL PRIMARY KEY,
                FeetPerPaperInch REAL NOT NULL,
                Caption TEXT NOT NULL,
                FOREIGN KEY (PageId) REFERENCES Page (Id)
            )
            """);
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS PageOverlay (
                Id TEXT NOT NULL PRIMARY KEY,
                HostPageId TEXT NOT NULL,
                SourcePageId TEXT NOT NULL,
                Color TEXT NOT NULL,
                OverlayX1 REAL,
                OverlayY1 REAL,
                SheetX1 REAL,
                SheetY1 REAL,
                OverlayX2 REAL,
                OverlayY2 REAL,
                SheetX2 REAL,
                SheetY2 REAL,
                Mode TEXT NOT NULL DEFAULT 'Move',
                Angle REAL NOT NULL DEFAULT 0,
                Visible INTEGER NOT NULL DEFAULT 1,
                FOREIGN KEY (HostPageId) REFERENCES Page (Id),
                FOREIGN KEY (SourcePageId) REFERENCES Page (Id)
            )
            """);
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS PageGroup (
                Id TEXT NOT NULL PRIMARY KEY,
                Name TEXT NOT NULL,
                ParentId TEXT,
                CHECK (length(trim(Name)) > 0),
                CHECK (ParentId IS NULL OR ParentId <> Id),
                FOREIGN KEY (ParentId) REFERENCES PageGroup (Id)
            )
            """);
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS PageGroupPage (
                PageId TEXT NOT NULL PRIMARY KEY,
                GroupId TEXT NOT NULL,
                FOREIGN KEY (PageId) REFERENCES Page (Id),
                FOREIGN KEY (GroupId) REFERENCES PageGroup (Id)
            )
            """);
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS UiState (
                Key TEXT NOT NULL PRIMARY KEY,
                Value TEXT NOT NULL
            )
            """);
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS OpenTab (
                Ordinal INTEGER PRIMARY KEY,
                PageId TEXT NOT NULL,
                Active INTEGER NOT NULL
            )
            """);
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS OpenTabExpand (
                Ordinal INTEGER NOT NULL,
                FolderId TEXT NOT NULL,
                PRIMARY KEY (Ordinal, FolderId)
            )
            """);

        JobSqlite.RequireColumns(
            connection,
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
        JobSqlite.RequireColumns(connection, null, "PageScale", "PageId", "FeetPerPaperInch", "Caption");
        JobSqlite.RequireColumns(
            connection,
            null,
            "PageOverlay",
            "Id",
            "HostPageId",
            "SourcePageId",
            "Color",
            "OverlayX1",
            "OverlayY1",
            "SheetX1",
            "SheetY1",
            "OverlayX2",
            "OverlayY2",
            "SheetX2",
            "SheetY2",
            "Mode",
            "Angle",
            "Visible");
        JobSqlite.RequireColumns(connection, null, "PageGroup", "Id", "Name", "ParentId");
        JobSqlite.RequireColumns(connection, null, "PageGroupPage", "PageId", "GroupId");
        JobSqlite.RequireColumns(connection, null, "UiState", "Key", "Value");
        JobSqlite.RequireColumns(connection, null, "OpenTab", "Ordinal", "PageId", "Active");
        JobSqlite.RequireColumns(connection, null, "OpenTabExpand", "Ordinal", "FolderId");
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
