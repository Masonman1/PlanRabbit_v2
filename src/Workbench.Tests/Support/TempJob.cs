using Microsoft.Data.Sqlite;

namespace Workbench.Tests.Support;

public static class TempJob
{
    public static string CreateFolder(string root)
    {
        var jobFolder = Path.Combine(root, "job");
        Directory.CreateDirectory(Path.Combine(jobFolder, "plans"));
        Directory.CreateDirectory(Path.Combine(jobFolder, "pages"));
        return jobFolder;
    }

    public static string DatabasePath(string jobFolder)
    {
        return Path.Combine(jobFolder, "project.sqlite");
    }

    public static void InsertPage(string jobPath, string pageId)
    {
        using var connection = TempCatalog.OpenFile(jobPath);
        using var command = connection.CreateCommand();
        command.CommandText =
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
            );
            INSERT INTO Page (
                Id, SortOrder, Title, FilePath, Dpi, SourcePath, SourcePageIndex,
                PixelWidth, PixelHeight, Photometric, Rotation, WidthInches, HeightInches, LevelDegrees)
            VALUES (
                $id, 0, 'Page', 'pages/page.tif', 200, 'plans/page.pdf', 0,
                1, 1, 'RGB', 0, 1, 1, 0);
            """;
        command.Parameters.AddWithValue("$id", pageId);
        command.ExecuteNonQuery();
    }

    public static void CreateAgedBag(string jobPath)
    {
        using var connection = TempCatalog.OpenFile(jobPath);
        using var command = connection.CreateCommand();
        command.CommandText =
            """
            CREATE TABLE GeometryBag (
                InstanceId TEXT NOT NULL,
                Name TEXT NOT NULL,
                Formula TEXT NOT NULL,
                InputUnits TEXT NOT NULL DEFAULT '',
                Units TEXT NOT NULL,
                Locked INTEGER NOT NULL,
                Input INTEGER NOT NULL,
                AdvancedGroup TEXT NOT NULL DEFAULT '',
                Result TEXT NOT NULL DEFAULT '',
                OrderIndex INTEGER NOT NULL DEFAULT 0,
                PRIMARY KEY (InstanceId, Name)
            );
            INSERT INTO GeometryBag (
                InstanceId, Name, Formula, InputUnits, Units, Locked, Input, AdvancedGroup, Result, OrderIndex)
            VALUES ('aged', 'Qty', '1.23456', '', '', 0, 0, '', '', 0);
            INSERT INTO GeometryBag (
                InstanceId, Name, Formula, InputUnits, Units, Locked, Input, AdvancedGroup, Result, OrderIndex)
            VALUES ('aged', 'Name', 'Linear', '', '', 0, 0, '', '', 1);
            """;
        command.ExecuteNonQuery();
    }
}
