using Microsoft.Data.Sqlite;
using Workbench.Data;
using Workbench.Domain;
using Workbench.Tests.Support;
using Xunit;

namespace Workbench.Tests.Data.Property;

public static class CatalogFormColumnsTests
{
    [Fact]
    public static void ExistingCatalogOpensWithFormDefaults()
    {
        using var workspace = new TempWorkspace("planrabbit-form-columns-");
        var catalogPath = Path.Combine(workspace.Root, "catalog.sqlite");
        TempCatalog.CreateOld(catalogPath, Seed);
        using (var opened = new AppCatalog(catalogPath).Open())
        {
            Assert.Equal("", Text(opened, "SELECT FormGridWidth FROM ToolTemplate WHERE Id = $id"));
            Assert.Equal("", Text(opened, "SELECT FormGridHeight FROM ToolTemplate WHERE Id = $id"));
            Assert.Equal("keep-formula", Text(opened, "SELECT Formula FROM DefaultProperty WHERE Name = 'Name'"));
            Assert.Equal(0L, Integer(opened, "SELECT OnForm FROM DefaultProperty WHERE Name = 'Name'"));
            Assert.Equal(0L, Integer(opened, "SELECT FormOrder FROM DefaultProperty WHERE Name = 'Name'"));
            Assert.Equal("", Text(opened, "SELECT FormWidth FROM DefaultProperty WHERE Name = 'Name'"));
            Assert.Equal("", Text(opened, "SELECT FormHeight FROM DefaultProperty WHERE Name = 'Name'"));
            Assert.Equal("", Text(opened, "SELECT FormX FROM DefaultProperty WHERE Name = 'Name'"));
            Assert.Equal("", Text(opened, "SELECT FormY FROM DefaultProperty WHERE Name = 'Name'"));
            Assert.Equal("", Text(opened, "SELECT FormLabelGap FROM DefaultProperty WHERE Name = 'Name'"));
            Assert.Equal("", Text(opened, "SELECT FormLeadingGap FROM DefaultProperty WHERE Name = 'Name'"));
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
        Assert.Equal("keep-formula", Text(again, "SELECT Formula FROM DefaultProperty WHERE Name = 'Name'"));
        Assert.Equal(0L, Integer(again, "SELECT OnForm FROM DefaultProperty WHERE Name = 'Name'"));
        Assert.Equal("bag-formula", Text(again, "SELECT Formula FROM ToolBag WHERE ToolId = $id"));
        Assert.Equal("sentinel-layout", Text(again, "SELECT Value FROM Preference WHERE Key = 'form-layout'"));
    }

    private static void Seed(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText =
            """
            INSERT INTO ToolTemplate (Id, Kind, IsDefault)
            VALUES ($id, $kind, 1);
            INSERT INTO DefaultProperty (
                "Group", Name, ValueType, Unit, Formula, Input,
                InputCondition, Units, OrderIndex, FormPlacement, Locked, AdvancedGroup, InputUnits)
            VALUES ('_Item', 'Name', 'Text', '', 'keep-formula', 0, '', '', 0, '', 0, 'Item', '');
            INSERT INTO ToolBag (
                ToolId, Name, ValueType, Unit, Formula, Input,
                InputCondition, Units, OrderIndex, FormPlacement, Locked, AdvancedGroup, InputUnits)
            VALUES ($id, 'Name', 'Text', '', 'bag-formula', 0, '', '', 0, '', 0, 'Item', '');
            INSERT INTO Preference (Key, Value) VALUES ('form-layout', 'sentinel-layout');
            """;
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
