using Microsoft.Data.Sqlite;
using Workbench.Data;
using Workbench.Domain;
using Xunit;

namespace Workbench.Data.Tests;

public static class CatalogPropertyColumns
{
    private const string CustomId = "custom-type-tool";

    [Fact]
    public static void ExistingCatalogOpensWithTypeDefaults()
    {
        var root = Path.Combine(Path.GetTempPath(), "planrabbit-property-type-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var catalogPath = Path.Combine(root, "catalog.sqlite");
        try
        {
            CreateOldCatalog(catalogPath);
            using (var opened = new AppCatalog(catalogPath).Open())
            {
                Assert.Equal(2L, Integer(opened, "SELECT COUNT(*) FROM DefaultProperty"));
                AssertDefinition(opened, "DefaultProperty", "Name", AppCatalog.TypeText, "Text");
                AssertDefinition(opened, "DefaultProperty", "Qty", AppCatalog.TypeNumber, "Number");
                AssertDefinition(opened, "ToolBag", "Name", AppCatalog.TypeText, "Text");
                AssertDefinition(opened, "ToolBag", "Qty", AppCatalog.TypeNumber, "Number");
                Assert.Equal(AppCatalog.TypeText, Text(opened, "SELECT Type FROM ToolBag WHERE ToolId = $custom AND Label = 'Name'"));
                Assert.Equal(AppCatalog.TypeNumber, Text(opened, "SELECT Type FROM ToolBag WHERE ToolId = $custom AND Label = 'Qty'"));
            }

            SaveType(catalogPath, ToolTemplate.LinearDefaultId, "_Item", "Qty", AppCatalog.TypeCheckBox);
            SaveType(catalogPath, CustomId, "", "Qty", AppCatalog.TypeCheckBox);
            using (var saved = new AppCatalog(catalogPath).Open())
            {
                AssertDefinition(saved, "DefaultProperty", "Qty", AppCatalog.TypeCheckBox, "Number");
                AssertDefinition(saved, "DefaultProperty", "Name", AppCatalog.TypeText, "Text");
                Assert.Equal(AppCatalog.TypeCheckBox, Text(saved, "SELECT Type FROM ToolBag WHERE ToolId = $custom AND Label = 'Qty'"));
                Assert.Equal("Number", Text(saved, "SELECT ValueType FROM ToolBag WHERE ToolId = $custom AND Label = 'Qty'"));
            }

            var rejected = Require(catalogPath, ToolTemplate.LinearDefaultId, "_Item", "Qty");
            rejected.Type = "bool";
            Assert.Throws<InvalidOperationException>(() => Save(catalogPath, ToolTemplate.LinearDefaultId, "Qty", rejected));
            using (var again = new AppCatalog(catalogPath).Open())
            {
                AssertDefinition(again, "DefaultProperty", "Qty", AppCatalog.TypeCheckBox, "Number");
                AssertDefinition(again, "DefaultProperty", "Name", AppCatalog.TypeText, "Text");
                Assert.Equal(AppCatalog.TypeCheckBox, Text(again, "SELECT Type FROM ToolBag WHERE ToolId = $custom AND Label = 'Qty'"));
                Assert.Equal(AppCatalog.TypeText, Text(again, "SELECT Type FROM ToolBag WHERE ToolId = $custom AND Label = 'Name'"));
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
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }

    [Fact]
    public static void WriteDefaultPropertySetsTypeOnThatRowOnly()
    {
        var root = Path.Combine(Path.GetTempPath(), "planrabbit-property-write-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var catalogPath = Path.Combine(root, "catalog.sqlite");
        try
        {
            CreateOldCatalog(catalogPath);
            using (var opened = new AppCatalog(catalogPath).Open())
            {
                AssertDefinition(opened, "DefaultProperty", "Qty", AppCatalog.TypeNumber, "Number");
                AssertDefinition(opened, "ToolBag", "Qty", AppCatalog.TypeNumber, "Number");
            }

            var catalog = new AppCatalog(catalogPath);
            var qty = Require(catalogPath, ToolTemplate.LinearDefaultId, "_Item", "Qty");
            qty.Type = AppCatalog.TypeCheckBox;
            qty.DecimalPlaces = 2;
            qty.Hidden = 1;
            Assert.Equal(1, catalog.WriteDefaultProperty(qty, "Type"));
            Assert.Equal(1, catalog.WriteDefaultProperty(qty, "DecimalPlaces"));
            Assert.Equal(1, catalog.WriteDefaultProperty(qty, "Hidden"));

            var rejected = Require(catalogPath, ToolTemplate.LinearDefaultId, "_Item", "Qty");
            rejected.Type = "bool";
            Assert.Equal(0, catalog.WriteDefaultProperty(rejected, "Type"));

            using (var saved = new AppCatalog(catalogPath).Open())
            {
                AssertStored(saved, "DefaultProperty", "Qty", AppCatalog.TypeCheckBox, 2, 1, "", 0);
                AssertDefinition(saved, "DefaultProperty", "Name", AppCatalog.TypeText, "Text");
                AssertStored(saved, "ToolBag", "Qty", AppCatalog.TypeNumber, 0, 0, "", 0);
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }

    [Fact]
    public static void InsertDefaultPropertyWritesThatRowOnly()
    {
        var root = Path.Combine(Path.GetTempPath(), "planrabbit-property-insert-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var catalogPath = Path.Combine(root, "catalog.sqlite");
        try
        {
            CreateOldCatalog(catalogPath);
            var catalog = new AppCatalog(catalogPath);
            Assert.Equal(1, catalog.InsertDefaultProperty(Added("_Item", "Added", AppCatalog.TypeText, "ea", 2, 1, true)));
            Assert.Equal(1, catalog.InsertDefaultProperty(Added("_Linear", "Added", AppCatalog.TypeCheckBox, "", 0, 0, false)));
            using var saved = catalog.Open();
            Assert.Equal(AppCatalog.TypeText, Text(saved, "SELECT Type FROM DefaultProperty WHERE \"Group\" = '_Item' AND Label = $label", "Added"));
            Assert.Equal(2L, Integer(saved, "SELECT DecimalPlaces FROM DefaultProperty WHERE \"Group\" = '_Item' AND Label = $label", "Added"));
            Assert.Equal(1L, Integer(saved, "SELECT Hidden FROM DefaultProperty WHERE \"Group\" = '_Item' AND Label = $label", "Added"));
            Assert.Equal("ea", Text(saved, "SELECT Units FROM DefaultProperty WHERE \"Group\" = '_Item' AND Label = $label", "Added"));
            Assert.Equal(1L, Integer(saved, "SELECT Locked FROM DefaultProperty WHERE \"Group\" = '_Item' AND Label = $label", "Added"));
            Assert.Equal(AppCatalog.TypeText, Text(saved, "SELECT ValueType FROM DefaultProperty WHERE \"Group\" = '_Item' AND Label = $label", "Added"));
            Assert.Equal("added-formula", Text(saved, "SELECT Formula FROM DefaultProperty WHERE \"Group\" = '_Item' AND Label = $label", "Added"));
            Assert.Equal(AppCatalog.TypeCheckBox, Text(saved, "SELECT Type FROM DefaultProperty WHERE \"Group\" = '_Linear' AND Label = $label", "Added"));
            Assert.Equal(AppCatalog.TypeNumber, Text(saved, "SELECT ValueType FROM DefaultProperty WHERE \"Group\" = '_Linear' AND Label = $label", "Added"));
            AssertDefinition(saved, "DefaultProperty", "Name", AppCatalog.TypeText, "Text");
            Assert.Equal("keep-name", Text(saved, "SELECT Formula FROM DefaultProperty WHERE Label = $label", "Name"));
            AssertStored(saved, "ToolBag", "Qty", AppCatalog.TypeNumber, 0, 0, "", 0);
            Assert.Equal("custom-qty", Text(saved, "SELECT Formula FROM ToolBag WHERE ToolId = $custom AND Label = $label", "Qty"));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }

    [Fact]
    public static void InsertDefaultPropertyRefuses()
    {
        var root = Path.Combine(Path.GetTempPath(), "planrabbit-property-insert-refuse-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var catalogPath = Path.Combine(root, "catalog.sqlite");
        try
        {
            CreateOldCatalog(catalogPath);
            var catalog = new AppCatalog(catalogPath);
            var empty = Added("_Item", "   ", AppCatalog.TypeText, "", 0, 0, false);
            var unknown = Added("Nope", "Added", AppCatalog.TypeText, "", 0, 0, false);
            var duplicate = Added("_Item", "Name", AppCatalog.TypeText, "", 0, 0, false);
            var primitive = Added("_Takeoff Item", GeometryPrimitive.LinearTotal, AppCatalog.TypeNumber, "", 0, 0, false);
            Assert.Equal(0, catalog.InsertDefaultProperty(empty));
            Assert.Equal(0, catalog.InsertDefaultProperty(unknown));
            Assert.Equal(0, catalog.InsertDefaultProperty(duplicate));
            Assert.Equal(0, catalog.InsertDefaultProperty(primitive));
            using var saved = catalog.Open();
            Assert.Equal(2L, Integer(saved, "SELECT COUNT(*) FROM DefaultProperty"));
            AssertDefinition(saved, "DefaultProperty", "Name", AppCatalog.TypeText, "Text");
            AssertDefinition(saved, "DefaultProperty", "Qty", AppCatalog.TypeNumber, "Number");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }

    [Fact]
    public static void DeleteDefaultPropertyRemovesOneUnlockedRow()
    {
        var root = Path.Combine(Path.GetTempPath(), "planrabbit-property-delete-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var catalogPath = Path.Combine(root, "catalog.sqlite");
        try
        {
            CreateOldCatalog(catalogPath);
            var catalog = new AppCatalog(catalogPath);
            using (var opened = catalog.Open())
            {
                using var command = opened.CreateCommand();
                command.CommandText =
                    """
                    INSERT INTO DefaultProperty (
                        "Group", Label, ValueType, Unit, Formula, Input,
                        InputCondition, Units, OrderIndex, FormPlacement, Locked, AdvancedGroup, InputUnits)
                    VALUES ('_Takeoff Item', '!LinearTotal', 'Number', '', '', 0, '', '', 0, '', 0, 'Takeoff Data', '')
                    """;
                command.ExecuteNonQuery();
            }

            Assert.Equal(1, catalog.DeleteDefaultProperty("_Item", "Qty"));
            Assert.Null(catalog.ReadDefaultProperty("_Item", "Qty"));
            Assert.NotNull(catalog.ReadDefaultProperty("_Item", "Name"));
            var name = Require(catalogPath, ToolTemplate.LinearDefaultId, "_Item", "Name");
            name.Locked = true;
            Assert.Equal(1, catalog.WriteDefaultProperty(name, "Locked"));
            Assert.Equal(0, catalog.DeleteDefaultProperty("_Item", "Name"));
            Assert.NotNull(catalog.ReadDefaultProperty("_Item", "Name"));
            Assert.Equal(0, catalog.DeleteDefaultProperty("_Takeoff Item", GeometryPrimitive.LinearTotal));
            Assert.NotNull(catalog.ReadDefaultProperty("_Takeoff Item", GeometryPrimitive.LinearTotal));
            Assert.Equal(0, catalog.DeleteDefaultProperty("_Item", "Missing"));
            using var saved = catalog.Open();
            AssertStored(saved, "ToolBag", "Qty", AppCatalog.TypeNumber, 0, 0, "", 0);
            Assert.Equal("custom-qty", Text(saved, "SELECT Formula FROM ToolBag WHERE ToolId = $custom AND Label = $label", "Qty"));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }

    [Fact]
    public static void SaveToolCustomInsertsAndDeletesThatToolOnly()
    {
        var root = Path.Combine(Path.GetTempPath(), "planrabbit-property-save-custom-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var catalogPath = Path.Combine(root, "catalog.sqlite");
        try
        {
            CreateOldCatalog(catalogPath);
            using (var opened = new AppCatalog(catalogPath).Open())
            {
                Assert.Equal("keep-qty", Text(opened, "SELECT Formula FROM DefaultProperty WHERE Label = $label", "Qty"));
                Assert.Equal("bag-qty", Text(opened, "SELECT Formula FROM ToolBag WHERE ToolId = $id AND Label = $label", "Qty"));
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
            Assert.Equal("added-formula", Text(saved, "SELECT Formula FROM ToolBag WHERE ToolId = $custom AND Label = $label", "Added"));
            AssertStored(saved, "ToolBag", "Added", AppCatalog.TypeNumber, 1, 0, "ft", 0, custom: true);
            Assert.Equal(0L, Integer(saved, "SELECT COUNT(*) FROM ToolBag WHERE ToolId = $custom AND Label = 'Qty'"));
            Assert.Equal("custom-name", Text(saved, "SELECT Formula FROM ToolBag WHERE ToolId = $custom AND Label = $label", "Name"));
            Assert.Equal("keep-qty", Text(saved, "SELECT Formula FROM DefaultProperty WHERE Label = $label", "Qty"));
            Assert.Equal("bag-qty", Text(saved, "SELECT Formula FROM ToolBag WHERE ToolId = $id AND Label = $label", "Qty"));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }

    [Fact]
    public static void SaveToolDefaultInsertsAndDeletesInsideTypeGroups()
    {
        var root = Path.Combine(Path.GetTempPath(), "planrabbit-property-save-default-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var catalogPath = Path.Combine(root, "catalog.sqlite");
        try
        {
            CreateOldCatalog(catalogPath);
            var catalog = new AppCatalog(catalogPath);
            Assert.Equal(1, catalog.InsertDefaultProperty(Added("_Job", "Outside", AppCatalog.TypeText, "", 0, 0, false)));
            var drafts = DraftsOf(catalogPath, ToolTemplate.LinearDefaultId);
            drafts.RemoveAll(draft => string.Equals(draft.Origin, "Qty", StringComparison.Ordinal));
            drafts.Add(new PropertyDraft
            {
                Origin = "",
                Row = Added("_Item", "Added", AppCatalog.TypeText, "ea", 3, 1, true)
            });
            catalog.SaveTool(new ToolTemplate { Id = ToolTemplate.LinearDefaultId }, drafts, "", "");
            using var saved = catalog.Open();
            Assert.Equal("added-formula", Text(saved, "SELECT Formula FROM DefaultProperty WHERE \"Group\" = '_Item' AND Label = $label", "Added"));
            AssertStored(saved, "DefaultProperty", "Added", AppCatalog.TypeText, 3, 1, "ea", 1);
            Assert.Equal(0L, Integer(saved, "SELECT COUNT(*) FROM DefaultProperty WHERE Label = 'Qty'"));
            Assert.Equal("keep-name", Text(saved, "SELECT Formula FROM DefaultProperty WHERE Label = $label", "Name"));
            Assert.NotNull(catalog.ReadDefaultProperty("_Job", "Outside"));
            Assert.Equal("bag-qty", Text(saved, "SELECT Formula FROM ToolBag WHERE ToolId = $id AND Label = $label", "Qty"));
            Assert.Equal("custom-qty", Text(saved, "SELECT Formula FROM ToolBag WHERE ToolId = $custom AND Label = $label", "Qty"));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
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
            Label = label,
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
            ? " WHERE ToolId = $id AND Label = $label"
            : " WHERE Label = $label";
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
            ? " WHERE ToolId = " + tool + " AND Label = $label"
            : " WHERE Label = $label";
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
                Origin = item.Label ?? "",
                Row = item
            });
        }

        return drafts;
    }

    private static PropertyRecord Require(string catalogPath, string toolId, string group, string label)
    {
        var rows = toolId == ToolTemplate.LinearDefaultId
            ? new AppCatalog(catalogPath).ReadDefaultProperties()
            : new AppCatalog(catalogPath).ReadToolBag(toolId);
        foreach (var row in rows)
        {
            if (string.Equals(row.Label, label, StringComparison.Ordinal)
                && (group.Length == 0 || string.Equals(row.Group, group, StringComparison.Ordinal)))
                return row;
        }

        throw new InvalidOperationException(label);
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
            INSERT INTO ToolTemplate (Id, Kind, IsDefault) VALUES ($id, $kind, 1);
            INSERT INTO ToolTemplate (Id, Kind, IsDefault) VALUES ($custom, $kind, 0);
            INSERT INTO DefaultProperty (
                "Group", Label, ValueType, Unit, Formula, Input,
                InputCondition, Units, OrderIndex, FormPlacement, Locked, AdvancedGroup, InputUnits)
            VALUES
                ('_Item', 'Name', 'Text', '', 'keep-name', 0, '', '', 0, '', 0, 'Item', ''),
                ('_Item', 'Qty', 'Number', '', 'keep-qty', 0, '', '', 1, '', 0, 'Estimating', '');
            INSERT INTO ToolBag (
                ToolId, Label, ValueType, Unit, Formula, Input,
                InputCondition, Units, OrderIndex, FormPlacement, Locked, AdvancedGroup, InputUnits)
            VALUES
                ($id, 'Name', 'Text', '', 'bag-name', 0, '', '', 0, '', 0, 'Item', ''),
                ($id, 'Qty', 'Number', '', 'bag-qty', 0, '', '', 1, '', 0, 'Estimating', ''),
                ($custom, 'Name', 'Text', '', 'custom-name', 0, '', '', 0, '', 0, 'Item', ''),
                ($custom, 'Qty', 'Number', '', 'custom-qty', 0, '', '', 1, '', 0, 'Estimating', '');
            """;
        command.Parameters.AddWithValue("$path", AppStore.DefaultPath());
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
