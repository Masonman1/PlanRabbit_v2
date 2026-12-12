using Microsoft.Data.Sqlite;
using Workbench.Data;
using Workbench.Domain;
using Xunit;

namespace Workbench.Tests.Support;

public static class TempCatalog
{
    public static void CreateCurrent(string catalogPath)
    {
        using var connection = OpenFile(catalogPath);
        using var command = connection.CreateCommand();
        command.CommandText =
            """
            CREATE TABLE PropertyKey (
                Key TEXT NOT NULL PRIMARY KEY,
                Label TEXT NOT NULL,
                ValueType TEXT NOT NULL,
                Unit TEXT NOT NULL
            );
            CREATE TABLE Definition (
                Key TEXT NOT NULL,
                Kind TEXT NOT NULL,
                Expression TEXT NOT NULL,
                PRIMARY KEY (Key, Kind)
            );
            CREATE TABLE Preference (
                Key TEXT NOT NULL PRIMARY KEY,
                Value TEXT NOT NULL
            );
            CREATE TABLE Store (
                Path TEXT NOT NULL PRIMARY KEY,
                IsDefault INTEGER NOT NULL,
                SortOrder INTEGER NOT NULL
            );
            CREATE TABLE ToolTemplate (
                Id TEXT NOT NULL PRIMARY KEY,
                Kind TEXT NOT NULL,
                IsDefault INTEGER NOT NULL,
                FormGridWidth TEXT NOT NULL DEFAULT '',
                FormGridHeight TEXT NOT NULL DEFAULT ''
            );
            CREATE TABLE ProjectTemplate (
                Key TEXT NOT NULL PRIMARY KEY,
                Value TEXT NOT NULL
            );
            CREATE TABLE ProjectTemplatePrice (
                Key TEXT NOT NULL PRIMARY KEY,
                Value TEXT NOT NULL
            );
            INSERT INTO Store (Path, IsDefault, SortOrder) VALUES ($path, 1, 0);
            """;
        command.Parameters.AddWithValue("$path", AppStore.DefaultPath());
        command.ExecuteNonQuery();
    }

    public static void CreateOld(string catalogPath, Action<SqliteConnection> seed)
    {
        using var connection = OpenFile(catalogPath);
        using (var command = connection.CreateCommand())
        {
            command.CommandText =
                """
                CREATE TABLE PropertyKey (
                    Key TEXT NOT NULL PRIMARY KEY,
                    Label TEXT NOT NULL,
                    ValueType TEXT NOT NULL,
                    Unit TEXT NOT NULL
                );
                CREATE TABLE Definition (
                    Key TEXT NOT NULL,
                    Kind TEXT NOT NULL,
                    Expression TEXT NOT NULL,
                    PRIMARY KEY (Key, Kind)
                );
                CREATE TABLE Preference (
                    Key TEXT NOT NULL PRIMARY KEY,
                    Value TEXT NOT NULL
                );
                CREATE TABLE Store (
                    Path TEXT NOT NULL PRIMARY KEY,
                    IsDefault INTEGER NOT NULL,
                    SortOrder INTEGER NOT NULL
                );
                CREATE TABLE ToolTemplate (
                    Id TEXT NOT NULL PRIMARY KEY,
                    Kind TEXT NOT NULL,
                    IsDefault INTEGER NOT NULL
                );
                CREATE TABLE ProjectTemplate (
                    Key TEXT NOT NULL PRIMARY KEY,
                    Value TEXT NOT NULL
                );
                CREATE TABLE ProjectTemplatePrice (
                    Key TEXT NOT NULL PRIMARY KEY,
                    Value TEXT NOT NULL
                );
                CREATE TABLE DefaultProperty (
                    "Group" TEXT NOT NULL,
                    Name TEXT NOT NULL,
                    ValueType TEXT NOT NULL,
                    Unit TEXT NOT NULL,
                    Formula TEXT NOT NULL,
                    Input INTEGER NOT NULL,
                    InputCondition TEXT NOT NULL,
                    Units TEXT NOT NULL,
                    OrderIndex INTEGER NOT NULL,
                    FormPlacement TEXT NOT NULL,
                    Locked INTEGER NOT NULL,
                    AdvancedGroup TEXT NOT NULL DEFAULT '',
                    InputUnits TEXT NOT NULL DEFAULT '',
                    PRIMARY KEY ("Group", Name)
                );
                CREATE TABLE ToolBag (
                    ToolId TEXT NOT NULL,
                    Name TEXT NOT NULL,
                    ValueType TEXT NOT NULL,
                    Unit TEXT NOT NULL,
                    Formula TEXT NOT NULL,
                    Input INTEGER NOT NULL,
                    InputCondition TEXT NOT NULL,
                    Units TEXT NOT NULL,
                    OrderIndex INTEGER NOT NULL,
                    FormPlacement TEXT NOT NULL,
                    Locked INTEGER NOT NULL,
                    AdvancedGroup TEXT NOT NULL DEFAULT '',
                    InputUnits TEXT NOT NULL DEFAULT '',
                    PRIMARY KEY (ToolId, Name)
                );
                INSERT INTO Store (Path, IsDefault, SortOrder) VALUES ($path, 1, 0);
                """;
            command.Parameters.AddWithValue("$path", AppStore.DefaultPath());
            command.ExecuteNonQuery();
        }

        seed(connection);
    }

    public static void SaveStored(string catalogPath, string toolId, string group, string label, Action<PropertyRecord> edit)
    {
        var catalog = new AppCatalog(catalogPath);
        var stored = string.Equals(toolId, ToolTemplate.LinearDefaultId, StringComparison.Ordinal)
            ? catalog.ReadTypeProperties(ToolTemplate.LinearKind)
            : catalog.ReadToolBag(toolId);
        var drafts = new List<PropertyDraft>();
        var found = false;
        foreach (var item in stored)
        {
            var row = BagAssert.Copy(item);
            if (string.Equals(row.Name, label, StringComparison.Ordinal)
                && (group.Length == 0 || string.Equals(row.Group ?? "", group, StringComparison.Ordinal)))
            {
                edit(row);
                found = true;
            }

            drafts.Add(new PropertyDraft
            {
                Origin = item.Name ?? "",
                Row = row
            });
        }

        Assert.True(found, label);
        var grid = catalog.ReadFormGrid(toolId);
        catalog.SaveTool(new ToolTemplate { Id = toolId }, drafts, grid.Width, grid.Height);
    }

    public static List<PropertyRecord> Definitions(string catalogPath)
    {
        var catalog = new AppCatalog(catalogPath);
        var rows = new List<PropertyRecord>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var type in new[] { "Item", "Linear", "Area", "Count", "Segment", "Assembly", "Part", "Job" })
        {
            foreach (var row in catalog.ReadTypeProperties(type))
            {
                var key = (row.Group ?? "") + "\n" + (row.Name ?? "");
                if (!seen.Add(key))
                    continue;

                rows.Add(row);
            }
        }

        return rows;
    }

    public static SqliteConnection OpenFile(string path)
    {
        var connection = new SqliteConnection(FileConnection(path, SqliteOpenMode.ReadWriteCreate));
        connection.Open();
        return connection;
    }

    public static SqliteConnection OpenRead(string path)
    {
        var connection = new SqliteConnection(FileConnection(path, SqliteOpenMode.ReadOnly));
        connection.Open();
        return connection;
    }

    private static string FileConnection(string path, SqliteOpenMode mode)
    {
        return new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = mode,
            Pooling = false
        }.ConnectionString;
    }
}
