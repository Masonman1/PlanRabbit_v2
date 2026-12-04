using Microsoft.Data.Sqlite;
using Workbench.Data;
using Workbench.Domain;
using Xunit;

namespace Workbench.Data.Tests;

public static class CatalogFormColumns
{
    [Fact]
    public static void ExistingCatalogOpensWithFormDefaults()
    {
        var root = Path.Combine(Path.GetTempPath(), "planrabbit-form-columns-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var catalogPath = Path.Combine(root, "catalog.sqlite");
        try
        {
            CreateOldCatalog(catalogPath);
            using (var opened = new AppCatalog(catalogPath).Open())
            {
                Assert.Equal("Keep Me", Text(opened, "SELECT Name FROM ToolTemplate WHERE Id = $id"));
                Assert.Equal("", Text(opened, "SELECT FormGridWidth FROM ToolTemplate WHERE Id = $id"));
                Assert.Equal("", Text(opened, "SELECT FormGridHeight FROM ToolTemplate WHERE Id = $id"));
                Assert.Equal("keep-formula", Text(opened, "SELECT Formula FROM DefaultProperty WHERE Label = 'Name'"));
                Assert.Equal(0L, Integer(opened, "SELECT OnForm FROM DefaultProperty WHERE Label = 'Name'"));
                Assert.Equal(0L, Integer(opened, "SELECT FormOrder FROM DefaultProperty WHERE Label = 'Name'"));
                Assert.Equal("", Text(opened, "SELECT FormWidth FROM DefaultProperty WHERE Label = 'Name'"));
                Assert.Equal("", Text(opened, "SELECT FormHeight FROM DefaultProperty WHERE Label = 'Name'"));
                Assert.Equal("", Text(opened, "SELECT FormX FROM DefaultProperty WHERE Label = 'Name'"));
                Assert.Equal("", Text(opened, "SELECT FormY FROM DefaultProperty WHERE Label = 'Name'"));
                Assert.Equal("", Text(opened, "SELECT FormLabelGap FROM DefaultProperty WHERE Label = 'Name'"));
                Assert.Equal("", Text(opened, "SELECT FormLeadingGap FROM DefaultProperty WHERE Label = 'Name'"));
                Assert.Equal(1L, Integer(opened, "SELECT COUNT(*) FROM DefaultProperty"));
                Assert.Equal("bag-formula", Text(opened, "SELECT Formula FROM ToolBag WHERE ToolId = $id"));
                Assert.Equal(0L, Integer(opened, "SELECT OnForm FROM ToolBag WHERE ToolId = $id"));
                Assert.Equal(0L, Integer(opened, "SELECT FormOrder FROM ToolBag WHERE ToolId = $id"));
                Assert.Equal("", Text(opened, "SELECT FormWidth FROM ToolBag WHERE ToolId = $id"));
                Assert.Equal("", Text(opened, "SELECT FormHeight FROM ToolBag WHERE ToolId = $id"));
                Assert.Equal("", Text(opened, "SELECT FormX FROM ToolBag WHERE ToolId = $id"));
                Assert.Equal("", Text(opened, "SELECT FormY FROM ToolBag WHERE ToolId = $id"));
                Assert.Equal("", Text(opened, "SELECT FormLabelGap FROM ToolBag WHERE ToolId = $id"));
                Assert.Equal("", Text(opened, "SELECT FormLeadingGap FROM ToolBag WHERE ToolId = $id"));
                Assert.Equal("sentinel-layout", Text(opened, "SELECT Value FROM Preference WHERE Key = 'form-layout'"));
                using var mark = opened.CreateCommand();
                mark.CommandText = "UPDATE ToolTemplate SET FormGridWidth = '123' WHERE Id = $id";
                mark.Parameters.AddWithValue("$id", ToolTemplate.LinearDefaultId);
                Assert.Equal(1, mark.ExecuteNonQuery());
            }

            using var again = new AppCatalog(catalogPath).Open();
            Assert.Equal("123", Text(again, "SELECT FormGridWidth FROM ToolTemplate WHERE Id = $id"));
            Assert.Equal("Keep Me", Text(again, "SELECT Name FROM ToolTemplate WHERE Id = $id"));
            Assert.Equal("keep-formula", Text(again, "SELECT Formula FROM DefaultProperty WHERE Label = 'Name'"));
            Assert.Equal(0L, Integer(again, "SELECT OnForm FROM DefaultProperty WHERE Label = 'Name'"));
            Assert.Equal("bag-formula", Text(again, "SELECT Formula FROM ToolBag WHERE ToolId = $id"));
            Assert.Equal("sentinel-layout", Text(again, "SELECT Value FROM Preference WHERE Key = 'form-layout'"));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }

    private static void CreateOldCatalog(string catalogPath)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = catalogPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false
        }.ConnectionString);
        connection.Open();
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
                Name TEXT NOT NULL,
                SourceId TEXT NOT NULL,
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
                Label TEXT NOT NULL,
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
                PRIMARY KEY ("Group", Label)
            );
            CREATE TABLE ToolBag (
                ToolId TEXT NOT NULL,
                Label TEXT NOT NULL,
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
                PRIMARY KEY (ToolId, Label)
            );
            INSERT INTO Store (Path, IsDefault, SortOrder) VALUES ($path, 1, 0);
            INSERT INTO ToolTemplate (Id, Kind, Name, SourceId, IsDefault)
            VALUES ($id, $kind, 'Keep Me', '', 1);
            INSERT INTO DefaultProperty (
                "Group", Label, ValueType, Unit, Formula, Input,
                InputCondition, Units, OrderIndex, FormPlacement, Locked, AdvancedGroup, InputUnits)
            VALUES ('_Item', 'Name', 'Text', '', 'keep-formula', 0, '', '', 0, '', 0, 'Item', '');
            INSERT INTO ToolBag (
                ToolId, Label, ValueType, Unit, Formula, Input,
                InputCondition, Units, OrderIndex, FormPlacement, Locked, AdvancedGroup, InputUnits)
            VALUES ($id, 'Name', 'Text', '', 'bag-formula', 0, '', '', 0, '', 0, 'Item', '');
            INSERT INTO Preference (Key, Value) VALUES ('form-layout', 'sentinel-layout');
            """;
        command.Parameters.AddWithValue("$path", AppStore.DefaultPath());
        command.Parameters.AddWithValue("$id", ToolTemplate.LinearDefaultId);
        command.Parameters.AddWithValue("$kind", ToolTemplate.LinearKind);
        command.ExecuteNonQuery();
    }

    private static string Text(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("$id", ToolTemplate.LinearDefaultId);
        return Convert.ToString(command.ExecuteScalar()) ?? "";
    }

    private static long Integer(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("$id", ToolTemplate.LinearDefaultId);
        return Convert.ToInt64(command.ExecuteScalar());
    }
}
