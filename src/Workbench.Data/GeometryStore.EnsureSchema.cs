using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class GeometryStore
{
    internal static void RequireSchema(SqliteConnection connection)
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
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS GeometryInstance (
                Id TEXT PRIMARY KEY NOT NULL,
                ToolId TEXT NOT NULL,
                Type TEXT NOT NULL
            )
            """);
        if (JobSqlite.TableExists(connection, "GeometryBag") && !BagReady(connection))
            connection.Execute("DROP TABLE GeometryBag");

        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS GeometryBag (
                InstanceId TEXT NOT NULL,
                Label TEXT NOT NULL,
                Formula TEXT NOT NULL,
                InputUnits TEXT NOT NULL DEFAULT '',
                Units TEXT NOT NULL,
                Locked INTEGER NOT NULL,
                Input INTEGER NOT NULL,
                AdvancedGroup TEXT NOT NULL DEFAULT '',
                Result TEXT NOT NULL DEFAULT '',
                OrderIndex INTEGER NOT NULL DEFAULT 0,
                PRIMARY KEY (InstanceId, Label),
                FOREIGN KEY (InstanceId) REFERENCES GeometryInstance(Id) ON DELETE CASCADE
            )
            """);
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS GeometrySection (
                Id INTEGER PRIMARY KEY,
                InstanceId TEXT NOT NULL,
                PageId TEXT NOT NULL,
                Length REAL NOT NULL,
                Closed INTEGER NOT NULL DEFAULT 0,
                FOREIGN KEY (InstanceId) REFERENCES GeometryInstance(Id) ON DELETE CASCADE
            )
            """);
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS GeometryPoint (
                SectionId INTEGER NOT NULL,
                Ordinal INTEGER NOT NULL,
                X REAL NOT NULL,
                Y REAL NOT NULL,
                PRIMARY KEY (SectionId, Ordinal),
                FOREIGN KEY (SectionId) REFERENCES GeometrySection(Id) ON DELETE CASCADE
            )
            """);
        connection.Execute(
            """
            CREATE TABLE IF NOT EXISTS GeometryEdgeFlag (
                SectionId INTEGER NOT NULL,
                Ordinal INTEGER NOT NULL,
                Flag INTEGER NOT NULL,
                PRIMARY KEY (SectionId, Ordinal),
                FOREIGN KEY (SectionId) REFERENCES GeometrySection(Id) ON DELETE CASCADE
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
        JobSqlite.RequireColumns(connection, null, "GeometryInstance", "Id", "ToolId", "Type");
        JobSqlite.RequireColumns(
            connection,
            null,
            "GeometryBag",
            "InstanceId",
            "Label",
            "Formula",
            "InputUnits",
            "Units",
            "Locked",
            "Input",
            "AdvancedGroup",
            "Result",
            "OrderIndex");
        JobSqlite.RequireColumns(connection, null, "GeometrySection", "Id", "InstanceId", "PageId", "Length", "Closed");
        JobSqlite.RequireColumns(connection, null, "GeometryPoint", "SectionId", "Ordinal", "X", "Y");
        JobSqlite.RequireColumns(connection, null, "GeometryEdgeFlag", "SectionId", "Ordinal", "Flag");
    }

    private static bool BagReady(SqliteConnection connection)
    {
        foreach (var column in new[]
        {
            "Label",
            "Formula",
            "InputUnits",
            "Units",
            "Locked",
            "Input",
            "AdvancedGroup",
            "Result",
            "OrderIndex"
        })
        {
            var present = connection.ExecuteScalar<long>(
                "SELECT COUNT(*) FROM pragma_table_info('GeometryBag') WHERE name = '" + column + "'");
            if (present == 0)
                return false;
        }

        return true;
    }
}
