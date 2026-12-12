using Microsoft.Data.Sqlite;
using Workbench.Data;
using Workbench.Domain;
using Workbench.Tests.Support;
using Xunit;

namespace Workbench.Tests.Data.Property;

public static class CatalogPropertyColumnsTests
{
    private const string CustomId = "custom-type-tool";

    [Fact]
    public static void ExistingCatalogOpensWithTypeDefaults()
    {
        using var workspace = new TempWorkspace("planrabbit-property-type-");
        var catalogPath = Path.Combine(workspace.Root, "catalog.sqlite");
        TempCatalog.CreateOld(catalogPath, Seed);
        using (var opened = new AppCatalog(catalogPath).Open())
        {
            Assert.Equal(2L, Integer(opened, "SELECT COUNT(*) FROM DefaultProperty"));
            AssertDefinition(opened, "DefaultProperty", "Name", AppCatalog.TypeText, "Text");
            AssertDefinition(opened, "DefaultProperty", "Qty", AppCatalog.TypeNumber, "Number");
            AssertDefinition(opened, "ToolBag", "Name", AppCatalog.TypeText, "Text");
            AssertDefinition(opened, "ToolBag", "Qty", AppCatalog.TypeNumber, "Number");
            Assert.Equal(AppCatalog.TypeText, Text(opened, "SELECT Type FROM ToolBag WHERE ToolId = $custom AND Name = 'Name'"));
            Assert.Equal(AppCatalog.TypeNumber, Text(opened, "SELECT Type FROM ToolBag WHERE ToolId = $custom AND Name = 'Qty'"));
        }

        SaveType(catalogPath, ToolTemplate.LinearDefaultId, "_Item", "Qty", AppCatalog.TypeCheckBox);
        SaveType(catalogPath, CustomId, "", "Qty", AppCatalog.TypeCheckBox);
        using (var saved = new AppCatalog(catalogPath).Open())
        {
            AssertDefinition(saved, "DefaultProperty", "Qty", AppCatalog.TypeCheckBox, "Number");
            AssertDefinition(saved, "DefaultProperty", "Name", AppCatalog.TypeText, "Text");
            Assert.Equal(AppCatalog.TypeCheckBox, Text(saved, "SELECT Type FROM ToolBag WHERE ToolId = $custom AND Name = 'Qty'"));
            Assert.Equal("Number", Text(saved, "SELECT ValueType FROM ToolBag WHERE ToolId = $custom AND Name = 'Qty'"));
        }

        var rejected = Require(catalogPath, ToolTemplate.LinearDefaultId, "_Item", "Qty");
        rejected.Type = "bool";
        Assert.Throws<InvalidOperationException>(() => Save(catalogPath, ToolTemplate.LinearDefaultId, "Qty", rejected));
        using (var again = new AppCatalog(catalogPath).Open())
        {
            AssertDefinition(again, "DefaultProperty", "Qty", AppCatalog.TypeCheckBox, "Number");
            AssertDefinition(again, "DefaultProperty", "Name", AppCatalog.TypeText, "Text");
            Assert.Equal(AppCatalog.TypeCheckBox, Text(again, "SELECT Type FROM ToolBag WHERE ToolId = $custom AND Name = 'Qty'"));
            Assert.Equal(AppCatalog.TypeText, Text(again, "SELECT Type FROM ToolBag WHERE ToolId = $custom AND Name = 'Name'"));
        }

        SaveDefinition(catalogPath, ToolTemplate.LinearDefaultId, "_Item", "Qty", 2, 1, "ft", true);
        SaveDefinition(catalogPath, CustomId, "", "Qty", 3, 1, "ea", true);
        using (var defined = new AppCatalog(catalogPath).Open())
        {
            AssertStored(defined, "DefaultProperty", "Qty", AppCatalog.TypeCheckBox, 2, 1, "ft", 1);
            AssertStored(defined, "ToolBag", "Qty", AppCatalog.TypeCheckBox, 3, 1, "ea", 1, custom: true);
        }

        var rejectedDefined = Require(catalogPath, ToolTemplate.LinearDefaultId, "_Item", "Qty");
        rejectedDefined.Type = "bool";
        Assert.Throws<InvalidOperationException>(() => Save(catalogPath, ToolTemplate.LinearDefaultId, "Qty", rejectedDefined));
        var rejectedCustom = Require(catalogPath, CustomId, "", "Qty");
        rejectedCustom.Type = "bool";
        Assert.Throws<InvalidOperationException>(() => Save(catalogPath, CustomId, "Qty", rejectedCustom));
        using (var kept = new AppCatalog(catalogPath).Open())
        {
            AssertStored(kept, "DefaultProperty", "Qty", AppCatalog.TypeCheckBox, 2, 1, "ft", 1);
            AssertStored(kept, "ToolBag", "Qty", AppCatalog.TypeCheckBox, 3, 1, "ea", 1, custom: true);
        }
    }

    [Fact]
    public static void SaveToolCustomInsertsAndDeletesThatToolOnly()
    {
        using var workspace = new TempWorkspace("planrabbit-property-save-custom-");
        var catalogPath = Path.Combine(workspace.Root, "catalog.sqlite");
        TempCatalog.CreateOld(catalogPath, Seed);
        using (var opened = new AppCatalog(catalogPath).Open())
        {
            Assert.Equal("keep-qty", Text(opened, "SELECT Formula FROM DefaultProperty WHERE Name = $label", "Qty"));
            Assert.Equal("bag-qty", Text(opened, "SELECT Formula FROM ToolBag WHERE ToolId = $id AND Name = $label", "Qty"));
        }

        var drafts = DraftsOf(catalogPath, CustomId);
        drafts.RemoveAll(draft => string.Equals(draft.Origin, "Qty", StringComparison.Ordinal));
        drafts.Add(new PropertyDraft
        {
            Origin = "",
            Row = Added("", "Added", AppCatalog.TypeNumber, "ft", 1, 0, false)
        });
        new AppCatalog(catalogPath).SaveTool(new ToolTemplate { Id = CustomId }, drafts, "", "");
        using var saved = new AppCatalog(catalogPath).Open();
        Assert.Equal("added-formula", Text(saved, "SELECT Formula FROM ToolBag WHERE ToolId = $custom AND Name = $label", "Added"));
        AssertStored(saved, "ToolBag", "Added", AppCatalog.TypeNumber, 1, 0, "ft", 0, custom: true);
        Assert.Equal(0L, Integer(saved, "SELECT COUNT(*) FROM ToolBag WHERE ToolId = $custom AND Name = 'Qty'"));
        Assert.Equal("custom-name", Text(saved, "SELECT Formula FROM ToolBag WHERE ToolId = $custom AND Name = $label", "Name"));
        Assert.Equal("keep-qty", Text(saved, "SELECT Formula FROM DefaultProperty WHERE Name = $label", "Qty"));
        Assert.Equal("bag-qty", Text(saved, "SELECT Formula FROM ToolBag WHERE ToolId = $id AND Name = $label", "Qty"));
    }

    [Fact]
    public static void SaveToolDefaultInsertsAndDeletesInsideTypeGroups()
    {
        using var workspace = new TempWorkspace("planrabbit-property-save-default-");
        var catalogPath = Path.Combine(workspace.Root, "catalog.sqlite");
        TempCatalog.CreateOld(catalogPath, Seed);
        var catalog = new AppCatalog(catalogPath);
        using (var opened = catalog.Open())
        {
            using var command = opened.CreateCommand();
            command.CommandText =
                """
                INSERT INTO DefaultProperty (
                    "Group", Name, ValueType, Unit, Formula, Input,
                    InputCondition, Units, OrderIndex, FormPlacement, Locked, AdvancedGroup, InputUnits)
                VALUES ('_Job', 'Outside', 'Text', '', 'added-formula', 0, '', '', 0, '', 0, '', '')
                """;
            Assert.Equal(1, command.ExecuteNonQuery());
        }
        var drafts = DraftsOf(catalogPath, ToolTemplate.LinearDefaultId);
        drafts.RemoveAll(draft => string.Equals(draft.Origin, "Qty", StringComparison.Ordinal));
        drafts.Add(new PropertyDraft
        {
            Origin = "",
            Row = Added("_Item", "Added", AppCatalog.TypeText, "ea", 3, 1, true)
        });
        catalog.SaveTool(new ToolTemplate { Id = ToolTemplate.LinearDefaultId }, drafts, "", "");
        using var saved = catalog.Open();
        Assert.Equal("added-formula", Text(saved, "SELECT Formula FROM DefaultProperty WHERE \"Group\" = '_Item' AND Name = $label", "Added"));
        AssertStored(saved, "DefaultProperty", "Added", AppCatalog.TypeText, 3, 1, "ea", 1);
        Assert.Equal(0L, Integer(saved, "SELECT COUNT(*) FROM DefaultProperty WHERE Name = 'Qty'"));
        Assert.Equal("keep-name", Text(saved, "SELECT Formula FROM DefaultProperty WHERE Name = $label", "Name"));
        PropertyRecord? outside = null;
        foreach (var row in catalog.ReadTypeProperties("Job"))
        {
            if (string.Equals(row.Group, "_Job", StringComparison.Ordinal)
                && string.Equals(row.Name, "Outside", StringComparison.Ordinal))
            {
                outside = row;
                break;
            }
        }

        Assert.NotNull(outside);
        Assert.Equal("bag-qty", Text(saved, "SELECT Formula FROM ToolBag WHERE ToolId = $id AND Name = $label", "Qty"));
        Assert.Equal("custom-qty", Text(saved, "SELECT Formula FROM ToolBag WHERE ToolId = $custom AND Name = $label", "Qty"));
    }

    private static PropertyRecord Added(
        string group,
        string label,
        string type,
        string units,
        int decimalPlaces,
        int hidden,
        bool locked)
    {
        return new PropertyRecord
        {
            Group = group,
            Name = label,
            Type = type,
            Units = units,
            DecimalPlaces = decimalPlaces,
            Hidden = hidden,
            Locked = locked,
            Formula = "added-formula",
            Input = 0,
            InputUnits = "",
            AdvancedGroup = "",
            OnForm = 0,
            OrderIndex = 4
        };
    }

    private static void AssertDefinition(
        SqliteConnection connection,
        string table,
        string label,
        string type,
        string valueType)
    {
        var where = table == "ToolBag"
            ? " WHERE ToolId = $id AND Name = $label"
            : " WHERE Name = $label";
        Assert.Equal(type, Text(connection, "SELECT Type FROM " + table + where, label));
        Assert.Equal(valueType, Text(connection, "SELECT ValueType FROM " + table + where, label));
        Assert.Equal(0L, Integer(connection, "SELECT DecimalPlaces FROM " + table + where, label));
        Assert.Equal(0L, Integer(connection, "SELECT Hidden FROM " + table + where, label));
    }

    private static void AssertStored(
        SqliteConnection connection,
        string table,
        string label,
        string type,
        long decimalPlaces,
        long hidden,
        string units,
        long locked,
        bool custom = false)
    {
        var tool = custom ? "$custom" : "$id";
        var where = table == "ToolBag"
            ? " WHERE ToolId = " + tool + " AND Name = $label"
            : " WHERE Name = $label";
        Assert.Equal(type, Text(connection, "SELECT Type FROM " + table + where, label));
        Assert.Equal(decimalPlaces, Integer(connection, "SELECT DecimalPlaces FROM " + table + where, label));
        Assert.Equal(hidden, Integer(connection, "SELECT Hidden FROM " + table + where, label));
        Assert.Equal(units, Text(connection, "SELECT Units FROM " + table + where, label));
        Assert.Equal(locked, Integer(connection, "SELECT Locked FROM " + table + where, label));
    }

    private static void SaveDefinition(
        string catalogPath,
        string toolId,
        string group,
        string label,
        int decimalPlaces,
        int hidden,
        string units,
        bool locked)
    {
        var row = Require(catalogPath, toolId, group, label);
        row.DecimalPlaces = decimalPlaces;
        row.Hidden = hidden;
        row.Units = units;
        row.Locked = locked;
        Save(catalogPath, toolId, label, row);
    }

    private static void SaveType(string catalogPath, string toolId, string group, string label, string type)
    {
        var row = Require(catalogPath, toolId, group, label);
        row.Type = type;
        Save(catalogPath, toolId, label, row);
    }

    private static void Save(string catalogPath, string toolId, string label, PropertyRecord row)
    {
        var drafts = DraftsOf(catalogPath, toolId);
        for (var i = 0; i < drafts.Count; i++)
        {
            if (!string.Equals(drafts[i].Origin, label, StringComparison.Ordinal))
                continue;

            drafts[i] = new PropertyDraft
            {
                Origin = label,
                Row = row
            };
        }

        new AppCatalog(catalogPath).SaveTool(
            new ToolTemplate { Id = toolId },
            drafts,
            "",
            "");
    }

    private static List<PropertyDraft> DraftsOf(string catalogPath, string toolId)
    {
        var catalog = new AppCatalog(catalogPath);
        IReadOnlyList<PropertyRecord> stored = toolId == ToolTemplate.LinearDefaultId
            ? catalog.ReadTypeProperties(ToolTemplate.LinearKind)
            : catalog.ReadToolBag(toolId);
        var drafts = new List<PropertyDraft>();
        foreach (var item in stored)
        {
            drafts.Add(new PropertyDraft
            {
                Origin = item.Name ?? "",
                Row = item
            });
        }

        return drafts;
    }

    private static PropertyRecord Require(string catalogPath, string toolId, string group, string label)
    {
        var rows = toolId == ToolTemplate.LinearDefaultId
            ? new AppCatalog(catalogPath).ReadTypeProperties(ToolTemplate.LinearKind)
            : new AppCatalog(catalogPath).ReadToolBag(toolId);
        foreach (var row in rows)
        {
            if (string.Equals(row.Name, label, StringComparison.Ordinal)
                && (group.Length == 0 || string.Equals(row.Group, group, StringComparison.Ordinal)))
                return row;
        }

        throw new InvalidOperationException(label);
    }

    private static void Seed(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText =
            """
            INSERT INTO ToolTemplate (Id, Kind, IsDefault) VALUES ($id, $kind, 1);
            INSERT INTO ToolTemplate (Id, Kind, IsDefault) VALUES ($custom, $kind, 0);
            INSERT INTO DefaultProperty (
                "Group", Name, ValueType, Unit, Formula, Input,
                InputCondition, Units, OrderIndex, FormPlacement, Locked, AdvancedGroup, InputUnits)
            VALUES
                ('_Item', 'Name', 'Text', '', 'keep-name', 0, '', '', 0, '', 0, 'Item', ''),
                ('_Item', 'Qty', 'Number', '', 'keep-qty', 0, '', '', 1, '', 0, 'Estimating', '');
            INSERT INTO ToolBag (
                ToolId, Name, ValueType, Unit, Formula, Input,
                InputCondition, Units, OrderIndex, FormPlacement, Locked, AdvancedGroup, InputUnits)
            VALUES
                ($id, 'Name', 'Text', '', 'bag-name', 0, '', '', 0, '', 0, 'Item', ''),
                ($id, 'Qty', 'Number', '', 'bag-qty', 0, '', '', 1, '', 0, 'Estimating', ''),
                ($custom, 'Name', 'Text', '', 'custom-name', 0, '', '', 0, '', 0, 'Item', ''),
                ($custom, 'Qty', 'Number', '', 'custom-qty', 0, '', '', 1, '', 0, 'Estimating', '');
            """;
        command.Parameters.AddWithValue("$id", ToolTemplate.LinearDefaultId);
        command.Parameters.AddWithValue("$kind", ToolTemplate.LinearKind);
        command.Parameters.AddWithValue("$custom", CustomId);
        command.ExecuteNonQuery();
    }

    private static string Text(SqliteConnection connection, string sql, string label = "")
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("$id", ToolTemplate.LinearDefaultId);
        command.Parameters.AddWithValue("$custom", CustomId);
        command.Parameters.AddWithValue("$label", label);
        return Convert.ToString(command.ExecuteScalar()) ?? "";
    }

    private static long Integer(SqliteConnection connection, string sql, string label = "")
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("$id", ToolTemplate.LinearDefaultId);
        command.Parameters.AddWithValue("$custom", CustomId);
        command.Parameters.AddWithValue("$label", label);
        return Convert.ToInt64(command.ExecuteScalar());
    }
}
