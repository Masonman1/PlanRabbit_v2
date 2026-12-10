using System.Diagnostics;
using System.Globalization;
using Microsoft.Data.Sqlite;
using Workbench.Data;
using Workbench.Domain;
using Workbench.Editor;
using Xunit;

namespace Workbench.Data.Tests;

public static class PropertyInvariantChecker
{
    private const string DefaultInstanceId = "default-instance";

    private const string CustomInstanceId = "custom-instance";

    private const string PageId = "page-1";

    private const string DefaultInstanceName = "Default Takeoff";

    private const string DefaultInstanceColor = "#112233";

    private const string CustomInstanceName = "Custom Takeoff";

    private const string CustomInstanceColor = "#445566";

    private const string CustomToolName = "Custom Linear";

    private const string BagLabel = "Description";

    private const string DefaultGroup = "_Item";

    private const string DefaultLabel = "Item #";

    private const string ToolLabel = "Cost Code";

    private const string InstanceFormula = "instance-edit";

    private const string DefaultFormula = "default-edit";

    private const string ToolFormula = "tool-edit";

    private static readonly string[] Primitives = { "!LinearTotal", "!PointCount", "!SegmentCount" };

    public static int Main(string[] args)
    {
        if (args.Length == 2 && string.Equals(args[0], "--readback", StringComparison.Ordinal))
        {
            try
            {
                Readback(args[1]);
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                return 1;
            }
        }

        return 0;
    }

    [Fact]
    public static void DecimalPlacesCopiesOnceAndRoundOverrides()
    {
        var root = Path.Combine(Path.GetTempPath(), "planrabbit-places-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var catalogPath = Path.Combine(root, "catalog.sqlite");
            var jobFolder = Path.Combine(root, "job");
            var jobPath = Path.Combine(jobFolder, "project.sqlite");
            Directory.CreateDirectory(Path.Combine(jobFolder, "plans"));
            Directory.CreateDirectory(Path.Combine(jobFolder, "pages"));
            CreateCatalog(catalogPath);
            Assert.NotEmpty(Definitions(catalogPath));
            SaveStored(catalogPath, ToolTemplate.LinearDefaultId, "_Item", "Qty", row =>
            {
                row.Type = AppCatalog.TypeColor;
                row.DecimalPlaces = 3;
            });
            var tool = new AppCatalog(catalogPath).CopyLinear(new Dictionary<string, string>
            {
                [AppCatalog.ScaffoldName] = "Places Tool"
            });
            var copied = RequireBag(catalogPath, tool.Id, "Qty");
            Assert.Equal(3, copied.DecimalPlaces);
            Assert.Equal(AppCatalog.TypeColor, copied.Type);

            var store = new GeometryStore(jobPath);
            var instance = new GeometryInstance
            {
                Id = "places-instance",
                ToolId = tool.Id,
                Type = tool.Kind
            };
            store.WriteInstance(instance, "Places", "#112233", store.ReadInstanceSeed(instance, new AppCatalog(catalogPath)));
            Assert.Equal(3, new GeometryStore(jobPath).ReadInstanceProperty("places-instance", "Qty")!.DecimalPlaces);
            Assert.Equal(AppCatalog.TypeColor, new GeometryStore(jobPath).ReadInstanceProperty("places-instance", "Qty")!.Type);

            SaveStored(catalogPath, ToolTemplate.LinearDefaultId, "_Item", "Qty", row =>
            {
                row.Type = AppCatalog.TypeMemo;
                row.DecimalPlaces = 1;
            });
            var editedDefault = RequireDefinition(catalogPath, "_Item", "Qty");
            Assert.Equal(AppCatalog.TypeMemo, editedDefault.Type);
            Assert.Equal(1, editedDefault.DecimalPlaces);
            var keptTool = RequireBag(catalogPath, tool.Id, "Qty");
            Assert.Equal(AppCatalog.TypeColor, keptTool.Type);
            Assert.Equal(3, keptTool.DecimalPlaces);

            var places = new PropertyStore();
            var placesTarget = new PropertyTarget
            {
                Level = PropertyLevel.Instance,
                Id = "places-instance",
                JobFolder = jobFolder
            };
            var storedQty = places.Read(placesTarget, "Qty");
            Assert.NotNull(storedQty);
            Assert.Equal(1, places.WriteInstance(placesTarget, "Qty", new PropertyValue
            {
                Formula = "1.23456",
                InputUnits = storedQty.InputUnits,
                Units = storedQty.Units,
                ValueType = storedQty.ValueType,
                Input = storedQty.Input,
                Locked = storedQty.Locked,
                AdvancedGroup = storedQty.AdvancedGroup,
                OrderIndex = storedQty.OrderIndex,
                Type = storedQty.Type,
                DecimalPlaces = storedQty.DecimalPlaces
            }));
            SqliteConnection.ClearAllPools();
            var kept = new GeometryStore(jobPath).ReadInstanceProperty("places-instance", "Qty");
            Assert.NotNull(kept);
            Assert.Equal(3, kept.DecimalPlaces);
            Assert.Equal(AppCatalog.TypeColor, kept.Type);
            Assert.Equal("1.23456", kept.Formula);
            Assert.True(ColorField.Matches(kept.Type));
            Assert.True(BoolField.Matches(AppCatalog.TypeCheckBox));
            Assert.True(LineField.Matches(AppCatalog.TypeText));
            Assert.True(NumberField.Matches(AppCatalog.TypeNumber));
            Assert.True(MemoField.Matches(AppCatalog.TypeMemo));
            Assert.False(BoolField.Matches("bool"));
            Assert.False(ColorField.Matches("color"));
            Assert.False(MemoField.Matches("memo"));
            Assert.Equal("#112233", ShowKind("Color", "#112233", 2, AppCatalog.TypeColor));
            Assert.Equal("hello", ShowKind("Note", "hello", 2, AppCatalog.TypeMemo));
            Assert.Equal("1", ShowKind("Flag", "1", 2, AppCatalog.TypeCheckBox));
            Assert.Equal("1.235", Show("Qty", kept.Formula, kept.DecimalPlaces));
            Assert.Equal("1.235", NumberField.Present(kept.Formula, kept.Formula, kept.DecimalPlaces));
            Assert.Equal("1.23", Show("Qty", "Round(1.23456, 2)", 3));
            Assert.Equal("2", Show("Qty", "Round(1.5)", 3));
            Assert.Equal("1", Show("Qty", "Round(Round(1.239, 2))", 4));
            Assert.Equal("2.24", Show("Qty", "1+Round(1.239, 2)", 0));
            Assert.Equal("", Show("Qty", "RoundUp(1.2)", 3));
            Assert.Equal("3", Show("Qty", "1+2", 0));
            Assert.Equal("11", Show("Qty", "10.5", 0));
            Assert.Equal("Linear", ShowText("Name", "Linear", 3));
            var pair = FormulaMath.Results(
                new (string? Name, string? Formula, string? InputUnits, string? OutputUnits, string? Type, int DecimalPlaces)[]
                {
                    ("A", "Round(1.239, 1)", "", "", AppCatalog.TypeNumber, 4),
                    ("B", "[A]+0.111", "", "", AppCatalog.TypeNumber, 3)
                },
                GeometryPrimitive.Target.Empty,
                "");
            Assert.Equal("1.2", pair["A"]);
            Assert.Equal("1.311", pair["B"]);
            Assert.Equal("12.3 FT", NumberField.Present("12.3 FT", "1.23456", 3));
            Assert.False(PropertyRowCommands.AllowEdit(
                PropertySurface.Instance,
                new PropertyCommandRow { Name = "Qty", Selected = true }));
            Assert.True(PropertyRowCommands.AllowEdit(
                PropertySurface.Developer,
                new PropertyCommandRow { Name = "Qty", Selected = true }));
            Assert.True(PropertyRowCommands.AllowEdit(
                PropertySurface.CustomTool,
                new PropertyCommandRow { Name = "Qty", Selected = true }));

            var aged = Path.Combine(root, "aged", "project.sqlite");
            Directory.CreateDirectory(Path.GetDirectoryName(aged)!);
            CreateAgedBag(aged);
            Assert.Equal(0, new GeometryStore(aged).ReadInstanceProperty("aged", "Qty")!.DecimalPlaces);
            Assert.Equal(AppCatalog.TypeNumber, new GeometryStore(aged).ReadInstanceProperty("aged", "Qty")!.Type);
            Assert.Equal(AppCatalog.TypeText, new GeometryStore(aged).ReadInstanceProperty("aged", "Name")!.Type);
            Assert.Equal(0L, AgedPlaces(aged));
            using (var connection = OpenFile(aged))
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "UPDATE GeometryBag SET Type = $type WHERE InstanceId = 'aged' AND Name = 'Name'";
                command.Parameters.AddWithValue("$type", AppCatalog.TypeColor);
                command.ExecuteNonQuery();
            }

            Assert.Equal(AppCatalog.TypeColor, new GeometryStore(aged).ReadInstanceProperty("aged", "Name")!.Type);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }

    [Fact]
    public static void PropertyLayerRulesHold()
    {
        var root = Path.Combine(Path.GetTempPath(), "planrabbit-invariants-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var catalogPath = Path.Combine(root, "catalog.sqlite");
            var jobPath = Path.Combine(root, "job", "project.sqlite");
            Directory.CreateDirectory(Path.GetDirectoryName(jobPath)!);
            CreateCatalog(catalogPath);
            Run(catalogPath, jobPath);
            SqliteConnection.ClearAllPools();
            RunReadback(root);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }
    }

    private static void Readback(string root)
    {
        AssertFinal(Path.Combine(root, "catalog.sqlite"), Path.Combine(root, "job", "project.sqlite"));
    }

    private static void Run(string catalogPath, string jobPath)
    {
        var seeded = Snapshot(Definitions(catalogPath));
        Assert.NotEmpty(seeded);
        AssertLinearUntouched(catalogPath);
        Assert.False(new AppCatalog(catalogPath).CustomToolBag(ToolTemplate.LinearDefaultId));
        Assert.Equal("Linear", new AppCatalog(catalogPath).ReadItemName(ToolTemplate.LinearDefaultId));
        AssertPrimitivesZero(null);

        var typeRows = Snapshot(new AppCatalog(catalogPath).ReadTypeProperties(ToolTemplate.LinearKind));
        RequireLabel(typeRows, DefaultGroup, AppCatalog.ScaffoldName);
        RequireLabel(typeRows, DefaultGroup, AppCatalog.ScaffoldColor);
        RequireLabel(typeRows, DefaultGroup, BagLabel);
        RequireLabel(typeRows, DefaultGroup, DefaultLabel);
        RequireLabel(typeRows, DefaultGroup, ToolLabel);
        foreach (var name in Primitives)
            RequireLabel(typeRows, "_Takeoff Item", name);

        var tool = new AppCatalog(catalogPath).CopyLinear(new Dictionary<string, string>
        {
            [AppCatalog.ScaffoldName] = CustomToolName
        });
        Assert.Equal(Describe(seeded), Describe(Definitions(catalogPath)));
        Assert.True(new AppCatalog(catalogPath).CustomToolBag(tool.Id));
        Assert.Equal(CustomToolName, new AppCatalog(catalogPath).ReadItemName(tool.Id));
        Assert.Equal(CustomToolName, RequireLabel(new AppCatalog(catalogPath).ReadToolBag(tool.Id), "", AppCatalog.ScaffoldName).Formula);
        var toolBag = Snapshot(new AppCatalog(catalogPath).ReadToolBag(tool.Id));
        AssertToolBagMatchesType(typeRows, toolBag);
        AssertLinearUntouched(catalogPath);

        var defaultStore = new GeometryStore(jobPath);
        var defaultInstance = DefaultInstance();
        defaultStore.WriteInstance(
            defaultInstance,
            DefaultInstanceName,
            DefaultInstanceColor,
            defaultStore.ReadInstanceSeed(defaultInstance, new AppCatalog(catalogPath)));
        AssertGeometryCopy(
            typeRows,
            new GeometryStore(jobPath).ReadInstanceProperties(DefaultInstanceId),
            DefaultInstanceName,
            DefaultInstanceColor);
        Assert.Equal(Describe(seeded), Describe(Definitions(catalogPath)));
        Assert.Equal(Describe(toolBag), Describe(new AppCatalog(catalogPath).ReadToolBag(tool.Id)));
        AssertLinearUntouched(catalogPath);

        var customStore = new GeometryStore(jobPath);
        var customInstance = CustomInstance(tool.Id);
        customStore.WriteInstance(
            customInstance,
            CustomInstanceName,
            CustomInstanceColor,
            customStore.ReadInstanceSeed(customInstance, new AppCatalog(catalogPath)));
        AssertGeometryCopy(
            toolBag,
            new GeometryStore(jobPath).ReadInstanceProperties(CustomInstanceId),
            CustomInstanceName,
            CustomInstanceColor);
        Assert.Equal(Describe(seeded), Describe(Definitions(catalogPath)));
        Assert.Equal(Describe(toolBag), Describe(new AppCatalog(catalogPath).ReadToolBag(tool.Id)));
        AssertLinearUntouched(catalogPath);

        var created = new GeometryStore(jobPath).LoadJob();
        Assert.Equal(2, created.Count);
        var createdDefault = RequireInstance(created, DefaultInstanceId);
        var createdCustom = RequireInstance(created, CustomInstanceId);
        AssertIdentity(createdDefault, DefaultInstanceId, ToolTemplate.LinearDefaultId, ToolTemplate.LinearKind, 0);
        AssertIdentity(createdCustom, CustomInstanceId, tool.Id, tool.Kind, 0);
        AssertPrimitivesZero(createdDefault);
        AssertPrimitivesZero(createdCustom);
        AssertPrimitivesZero(null);
        AssertNameAndColor(DefaultInstanceId, jobPath, DefaultInstanceName, DefaultInstanceColor);
        AssertNameAndColor(CustomInstanceId, jobPath, CustomInstanceName, CustomInstanceColor);
        AssertInstanceShape();
        Assert.Equal(new[] { "Id", "ToolId", "Type" }, ReadInstanceColumns(jobPath));

        InsertPage(jobPath);
        var section = new GeometrySection { PageId = PageId };
        section.Points.Add(new GeometryPoint(0, 0, 0, 0));
        section.Points.Add(new GeometryPoint(0, 1, 10, 0));
        new GeometryStore(jobPath).WriteSection(DefaultInstance(), section, null);

        var drawn = new GeometryStore(jobPath).LoadJob();
        var drawnDefault = RequireInstance(drawn, DefaultInstanceId);
        var drawnCustom = RequireInstance(drawn, CustomInstanceId);
        var drawnSection = Assert.Single(drawnDefault.Sections);
        Assert.Equal(PageId, drawnSection.PageId);
        Assert.Equal(2, drawnSection.Points.Count);
        Assert.Empty(drawnCustom.Sections);
        var drawnTarget = GeometryPrimitive.Target.Instance(drawnDefault);
        Assert.Equal(2, GeometryPrimitive.Value(drawnTarget, GeometryPrimitive.PointCount));
        Assert.Equal(1, GeometryPrimitive.Value(drawnTarget, GeometryPrimitive.SegmentCount));
        Assert.Equal(drawnSection.Length, GeometryPrimitive.Value(drawnTarget, GeometryPrimitive.LinearTotal));
        AssertPrimitivesZero(drawnCustom);
        AssertPrimitivesZero(null);

        var defaultBag = Snapshot(new GeometryStore(jobPath).ReadInstanceProperties(DefaultInstanceId));
        var customBag = Snapshot(new GeometryStore(jobPath).ReadInstanceProperties(CustomInstanceId));
        new GeometryStore(jobPath).WriteInstanceBag(
            CustomInstanceId,
            new Dictionary<string, string> { [BagLabel] = InstanceFormula });
        Assert.Equal(Describe(WithFormula(customBag, "", BagLabel, InstanceFormula)), Describe(new GeometryStore(jobPath).ReadInstanceProperties(CustomInstanceId)));
        Assert.Equal(Describe(defaultBag), Describe(new GeometryStore(jobPath).ReadInstanceProperties(DefaultInstanceId)));
        Assert.Equal(Describe(toolBag), Describe(new AppCatalog(catalogPath).ReadToolBag(tool.Id)));
        Assert.Equal(Describe(seeded), Describe(Definitions(catalogPath)));
        AssertLinearUntouched(catalogPath);
        AssertIdentities(jobPath, tool.Id);

        var editedBag = Snapshot(new GeometryStore(jobPath).ReadInstanceProperties(CustomInstanceId));
        SaveStored(catalogPath, ToolTemplate.LinearDefaultId, DefaultGroup, DefaultLabel, row => row.Formula = DefaultFormula);
        var editedDefaults = WithFormula(seeded, DefaultGroup, DefaultLabel, DefaultFormula);
        Assert.Equal(Describe(editedDefaults), Describe(Definitions(catalogPath)));
        Assert.Equal(Describe(defaultBag), Describe(new GeometryStore(jobPath).ReadInstanceProperties(DefaultInstanceId)));
        Assert.Equal(Describe(editedBag), Describe(new GeometryStore(jobPath).ReadInstanceProperties(CustomInstanceId)));
        Assert.Equal(Describe(toolBag), Describe(new AppCatalog(catalogPath).ReadToolBag(tool.Id)));
        AssertLinearUntouched(catalogPath);
        AssertIdentities(jobPath, tool.Id);

        SaveStored(catalogPath, tool.Id, "", ToolLabel, row => row.Formula = ToolFormula);
        Assert.Equal(Describe(WithFormula(toolBag, "", ToolLabel, ToolFormula)), Describe(new AppCatalog(catalogPath).ReadToolBag(tool.Id)));
        Assert.Equal(Describe(editedDefaults), Describe(Definitions(catalogPath)));
        Assert.Equal(Describe(defaultBag), Describe(new GeometryStore(jobPath).ReadInstanceProperties(DefaultInstanceId)));
        Assert.Equal(Describe(editedBag), Describe(new GeometryStore(jobPath).ReadInstanceProperties(CustomInstanceId)));
        AssertLinearUntouched(catalogPath);
        AssertIdentities(jobPath, tool.Id);
        Assert.Equal(new[] { "Id", "ToolId", "Type" }, ReadInstanceColumns(jobPath));
    }

    private static void AssertFinal(string catalogPath, string jobPath)
    {
        Assert.Equal(new[] { "Id", "ToolId", "Type" }, ReadInstanceColumns(jobPath));
        AssertLinearUntouched(catalogPath);
        Assert.False(new AppCatalog(catalogPath).CustomToolBag(ToolTemplate.LinearDefaultId));
        Assert.Equal("Linear", new AppCatalog(catalogPath).ReadItemName(ToolTemplate.LinearDefaultId));

        var instances = new GeometryStore(jobPath).LoadJob();
        Assert.Equal(2, instances.Count);
        var defaultInstance = RequireInstance(instances, DefaultInstanceId);
        var customInstance = RequireInstance(instances, CustomInstanceId);
        AssertIdentity(defaultInstance, DefaultInstanceId, ToolTemplate.LinearDefaultId, ToolTemplate.LinearKind, 1);
        var section = Assert.Single(defaultInstance.Sections);
        Assert.Equal(PageId, section.PageId);
        Assert.Equal(2, section.Points.Count);
        AssertIdentity(customInstance, CustomInstanceId, customInstance.ToolId, ToolTemplate.LinearKind, 0);
        Assert.NotEqual(ToolTemplate.LinearDefaultId, customInstance.ToolId);
        Assert.True(new AppCatalog(catalogPath).CustomToolBag(customInstance.ToolId));
        Assert.Equal(CustomToolName, new AppCatalog(catalogPath).ReadItemName(customInstance.ToolId));

        AssertPrimitivesZero(null);
        AssertPrimitivesZero(customInstance);
        var storedTarget = GeometryPrimitive.Target.Instance(defaultInstance);
        Assert.Equal(2, GeometryPrimitive.Value(storedTarget, GeometryPrimitive.PointCount));
        Assert.Equal(1, GeometryPrimitive.Value(storedTarget, GeometryPrimitive.SegmentCount));
        Assert.Equal(section.Length, GeometryPrimitive.Value(storedTarget, GeometryPrimitive.LinearTotal));

        var typeRows = new AppCatalog(catalogPath).ReadTypeProperties(ToolTemplate.LinearKind);
        var defaults = Definitions(catalogPath);
        Assert.Equal(DefaultFormula, RequireLabel(defaults, DefaultGroup, DefaultLabel).Formula);
        Assert.Equal("", RequireLabel(defaults, DefaultGroup, ToolLabel).Formula);
        Assert.Equal("", RequireLabel(defaults, DefaultGroup, BagLabel).Formula);

        AssertFinalGeometry(
            typeRows,
            new GeometryStore(jobPath).ReadInstanceProperties(DefaultInstanceId),
            DefaultInstanceName,
            DefaultInstanceColor,
            "");
        AssertFinalGeometry(
            typeRows,
            new GeometryStore(jobPath).ReadInstanceProperties(CustomInstanceId),
            CustomInstanceName,
            CustomInstanceColor,
            InstanceFormula);
        AssertFinalToolBag(typeRows, new AppCatalog(catalogPath).ReadToolBag(customInstance.ToolId));
        AssertNameAndColor(DefaultInstanceId, jobPath, DefaultInstanceName, DefaultInstanceColor);
        AssertNameAndColor(CustomInstanceId, jobPath, CustomInstanceName, CustomInstanceColor);
    }

    private static void RunReadback(string root)
    {
        var start = new ProcessStartInfo
        {
            FileName = "dotnet",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        start.ArgumentList.Add("exec");
        start.ArgumentList.Add(typeof(PropertyInvariantChecker).Assembly.Location);
        start.ArgumentList.Add("--readback");
        start.ArgumentList.Add(root);
        using var process = Process.Start(start);
        Assert.NotNull(process);
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(60000))
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit();
        }

        var output = stdout.GetAwaiter().GetResult() + stderr.GetAwaiter().GetResult();
        Assert.True(process.ExitCode == 0, output);
    }

    private static void CreateCatalog(string catalogPath)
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

    private static void InsertPage(string jobPath)
    {
        using var connection = OpenFile(jobPath);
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
        command.Parameters.AddWithValue("$id", PageId);
        command.ExecuteNonQuery();
    }

    private static void AssertFinalGeometry(
        IReadOnlyList<PropertyRecord> typeRows,
        IReadOnlyList<PropertyRecord> bag,
        string name,
        string color,
        string description)
    {
        var expected = Index(typeRows, skipPrimitives: true);
        var actual = Index(bag, skipPrimitives: false);
        Assert.Equal(expected.Count, actual.Count);
        foreach (var pair in expected)
        {
            Assert.True(actual.ContainsKey(pair.Key), pair.Key);
            var formula = FormulaForBag(pair.Key, pair.Value.Formula, name, color, description);
            AssertCopiedColumns(pair.Value, actual[pair.Key], formula);
            Assert.Equal(pair.Value.Type, actual[pair.Key].Type);
            Assert.Equal(pair.Value.DecimalPlaces, actual[pair.Key].DecimalPlaces);
        }

        foreach (var primitive in Primitives)
            Assert.False(actual.ContainsKey(primitive), primitive);
    }

    private static void AssertFinalToolBag(IReadOnlyList<PropertyRecord> typeRows, IReadOnlyList<PropertyRecord> toolRows)
    {
        var expected = Index(typeRows, skipPrimitives: false);
        var actual = Index(toolRows, skipPrimitives: false);
        Assert.Equal(expected.Count, actual.Count);
        foreach (var pair in expected)
        {
            Assert.True(actual.ContainsKey(pair.Key), pair.Key);
            var formula = pair.Key == DefaultLabel ? ""
                : pair.Key == ToolLabel ? ToolFormula
                : pair.Key == AppCatalog.ScaffoldName ? CustomToolName
                : pair.Value.Formula;
            var row = actual[pair.Key];
            AssertCopiedColumns(pair.Value, row, formula);
            Assert.Equal(pair.Value.ValueType, row.ValueType);
            Assert.Equal(pair.Value.Type, row.Type);
            Assert.Equal(pair.Value.DecimalPlaces, row.DecimalPlaces);
            Assert.Equal(pair.Value.Hidden, row.Hidden);
            Assert.Equal(pair.Value.InputCondition, row.InputCondition);
            Assert.Equal(pair.Value.FormPlacement, row.FormPlacement);
            AssertFormColumns(pair.Value, row);
        }
    }

    private static string FormulaForBag(string label, string sourceFormula, string name, string color, string description)
    {
        if (label == AppCatalog.ScaffoldName)
            return name;

        if (label == AppCatalog.ScaffoldColor)
            return color;

        if (label == DefaultLabel)
            return "";

        if (label == BagLabel)
            return description;

        return sourceFormula;
    }

    private static void AssertGeometryCopy(
        IReadOnlyList<PropertyRecord> source,
        IReadOnlyList<PropertyRecord> bag,
        string name,
        string color)
    {
        var expected = Index(source, skipPrimitives: true);
        var actual = Index(bag, skipPrimitives: false);
        Assert.Equal(expected.Count, actual.Count);
        foreach (var pair in expected)
        {
            Assert.True(actual.ContainsKey(pair.Key), pair.Key);
            var formula = pair.Key == AppCatalog.ScaffoldName ? name
                : pair.Key == AppCatalog.ScaffoldColor ? color
                : pair.Value.Formula;
            AssertCopiedColumns(pair.Value, actual[pair.Key], formula);
            Assert.Equal(pair.Value.Type, actual[pair.Key].Type);
            Assert.Equal(pair.Value.DecimalPlaces, actual[pair.Key].DecimalPlaces);
        }

        foreach (var primitive in Primitives)
            Assert.False(actual.ContainsKey(primitive), primitive);
    }

    private static void AssertToolBagMatchesType(IReadOnlyList<PropertyRecord> typeRows, IReadOnlyList<PropertyRecord> toolRows)
    {
        var expected = Index(typeRows, skipPrimitives: false);
        var actual = Index(toolRows, skipPrimitives: false);
        Assert.Equal(expected.Count, actual.Count);
        foreach (var pair in expected)
        {
            Assert.True(actual.ContainsKey(pair.Key), pair.Key);
            var formula = pair.Key == AppCatalog.ScaffoldName ? CustomToolName : pair.Value.Formula;
            var row = actual[pair.Key];
            AssertCopiedColumns(pair.Value, row, formula);
            Assert.Equal(pair.Value.ValueType, row.ValueType);
            Assert.Equal(pair.Value.Type, row.Type);
            Assert.Equal(pair.Value.DecimalPlaces, row.DecimalPlaces);
            Assert.Equal(pair.Value.Hidden, row.Hidden);
            Assert.Equal(pair.Value.InputCondition, row.InputCondition);
            Assert.Equal(pair.Value.FormPlacement, row.FormPlacement);
            AssertFormColumns(pair.Value, row);
        }
    }

    private static void AssertFormColumns(PropertyRecord source, PropertyRecord row)
    {
        Assert.Equal(source.OnForm, row.OnForm);
        Assert.Equal(source.FormOrder, row.FormOrder);
        Assert.Equal(source.FormWidth, row.FormWidth);
        Assert.Equal(source.FormHeight, row.FormHeight);
        Assert.Equal(source.FormX, row.FormX);
        Assert.Equal(source.FormY, row.FormY);
        Assert.Equal(source.FormLabelGap, row.FormLabelGap);
        Assert.Equal(source.FormLeadingGap, row.FormLeadingGap);
    }

    private static void AssertCopiedColumns(PropertyRecord source, PropertyRecord bag, string formula)
    {
        Assert.True(string.Equals(formula, bag.Formula, StringComparison.Ordinal), bag.Name + " formula");
        Assert.True(string.Equals(source.InputUnits, bag.InputUnits, StringComparison.Ordinal), bag.Name + " input units");
        Assert.True(string.Equals(source.Units, bag.Units, StringComparison.Ordinal), bag.Name + " units");
        Assert.True(source.Locked == bag.Locked, bag.Name + " locked");
        Assert.True(source.Input == bag.Input, bag.Name + " input");
        Assert.True(string.Equals(source.AdvancedGroup, bag.AdvancedGroup, StringComparison.Ordinal), bag.Name + " group");
        Assert.True(source.OrderIndex == bag.OrderIndex, bag.Name + " order " + source.OrderIndex + " " + bag.OrderIndex);
    }

    private static void AssertNameAndColor(string instanceId, string jobPath, string name, string color)
    {
        var rows = new GeometryStore(jobPath).ReadInstanceProperties(instanceId);
        Assert.Equal(name, RequireLabel(rows, "", AppCatalog.ScaffoldName).Formula);
        Assert.Equal(color, RequireLabel(rows, "", AppCatalog.ScaffoldColor).Formula);
    }

    private static void AssertIdentities(string jobPath, string customToolId)
    {
        var instances = new GeometryStore(jobPath).LoadJob();
        AssertIdentity(RequireInstance(instances, DefaultInstanceId), DefaultInstanceId, ToolTemplate.LinearDefaultId, ToolTemplate.LinearKind, 1);
        AssertIdentity(RequireInstance(instances, CustomInstanceId), CustomInstanceId, customToolId, ToolTemplate.LinearKind, 0);
    }

    private static void AssertIdentity(GeometryInstance instance, string id, string toolId, string type, int sections)
    {
        Assert.Equal(id, instance.Id);
        Assert.Equal(toolId, instance.ToolId);
        Assert.Equal(type, instance.Type);
        Assert.Equal(sections, instance.Sections.Count);
    }

    private static void AssertInstanceShape()
    {
        var names = new List<string>();
        foreach (var property in typeof(GeometryInstance).GetProperties())
            names.Add(property.Name);

        names.Sort(StringComparer.Ordinal);
        Assert.Equal(new[] { "Id", "Sections", "ToolId", "Type" }, names);
    }

    private static void AssertPrimitivesZero(GeometryInstance? instance)
    {
        var target = instance is null
            ? GeometryPrimitive.Target.Empty
            : GeometryPrimitive.Target.Instance(instance);
        foreach (var name in Primitives)
            Assert.Equal(0, GeometryPrimitive.Value(target, name));
    }

    private static void AssertLinearUntouched(string catalogPath)
    {
        var linear = ReadLinearProbe(catalogPath);
        Assert.Equal(1, linear.IsDefault);
        Assert.Equal(0, linear.ToolBagRows);
    }

    private static GeometryInstance DefaultInstance()
    {
        return new GeometryInstance
        {
            Id = DefaultInstanceId,
            ToolId = ToolTemplate.LinearDefaultId,
            Type = ToolTemplate.LinearKind
        };
    }

    private static GeometryInstance CustomInstance(string toolId)
    {
        return new GeometryInstance
        {
            Id = CustomInstanceId,
            ToolId = toolId,
            Type = ToolTemplate.LinearKind
        };
    }

    private static GeometryInstance RequireInstance(IReadOnlyList<GeometryInstance> instances, string id)
    {
        GeometryInstance? found = null;
        foreach (var instance in instances)
        {
            if (!string.Equals(instance.Id, id, StringComparison.Ordinal))
                continue;

            Assert.True(found is null, id);
            found = instance;
        }

        Assert.True(found is not null, id);
        return found;
    }

    private static PropertyRecord RequireLabel(IReadOnlyList<PropertyRecord> rows, string group, string label)
    {
        PropertyRecord? found = null;
        foreach (var row in rows)
        {
            if (!string.Equals(row.Group, group, StringComparison.Ordinal) || !string.Equals(row.Name, label, StringComparison.Ordinal))
                continue;

            Assert.True(found is null, label);
            found = row;
        }

        Assert.True(found is not null, label);
        return found;
    }

    private static Dictionary<string, PropertyRecord> Index(IReadOnlyList<PropertyRecord> rows, bool skipPrimitives)
    {
        var index = new Dictionary<string, PropertyRecord>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            if (skipPrimitives && GeometryPrimitive.Is(row.Name))
                continue;

            Assert.False(index.ContainsKey(row.Name), row.Name);
            index[row.Name] = row;
        }

        return index;
    }

    private static List<PropertyRecord> Snapshot(IReadOnlyList<PropertyRecord> rows)
    {
        var copy = new List<PropertyRecord>(rows.Count);
        foreach (var row in rows)
            copy.Add(Copy(row));

        return copy;
    }

    private static List<PropertyRecord> WithFormula(IReadOnlyList<PropertyRecord> rows, string group, string label, string formula)
    {
        var copy = new List<PropertyRecord>(rows.Count);
        var found = false;
        foreach (var row in rows)
        {
            var next = Copy(row);
            if (string.Equals(next.Group, group, StringComparison.Ordinal) && string.Equals(next.Name, label, StringComparison.Ordinal))
            {
                next.Formula = formula;
                found = true;
            }

            copy.Add(next);
        }

        Assert.True(found, label);
        return copy;
    }

    private static PropertyRecord Copy(PropertyRecord row)
    {
        return new PropertyRecord
        {
            Group = row.Group,
            AdvancedGroup = row.AdvancedGroup,
            InputUnits = row.InputUnits,
            Name = row.Name,
            ValueType = row.ValueType,
            Formula = row.Formula,
            Input = row.Input,
            InputCondition = row.InputCondition,
            Units = row.Units,
            OrderIndex = row.OrderIndex,
            FormPlacement = row.FormPlacement,
            OnForm = row.OnForm,
            FormOrder = row.FormOrder,
            FormWidth = row.FormWidth,
            FormHeight = row.FormHeight,
            FormX = row.FormX,
            FormY = row.FormY,
            FormLabelGap = row.FormLabelGap,
            FormLeadingGap = row.FormLeadingGap,
            Type = row.Type,
            DecimalPlaces = row.DecimalPlaces,
            Hidden = row.Hidden,
            Locked = row.Locked
        };
    }

    private static string Describe(IReadOnlyList<PropertyRecord> rows)
    {
        var lines = new List<string>(rows.Count);
        foreach (var row in rows)
        {
            lines.Add(string.Join(
                "|",
                row.Group,
                row.Name,
                row.Formula,
                row.ValueType,
                row.InputUnits,
                row.Units,
                row.InputCondition,
                row.FormPlacement,
                row.OnForm.ToString(CultureInfo.InvariantCulture),
                row.FormOrder.ToString(CultureInfo.InvariantCulture),
                row.FormWidth,
                row.FormHeight,
                row.FormX,
                row.FormY,
                row.FormLabelGap,
                row.FormLeadingGap,
                row.Type,
                row.DecimalPlaces.ToString(CultureInfo.InvariantCulture),
                row.Hidden.ToString(CultureInfo.InvariantCulture),
                row.AdvancedGroup,
                row.Input.ToString(CultureInfo.InvariantCulture),
                row.OrderIndex.ToString(CultureInfo.InvariantCulture),
                row.Locked ? "1" : "0"));
        }

        lines.Sort(StringComparer.Ordinal);
        return string.Join("\n", lines);
    }

    private static (long IsDefault, long ToolBagRows) ReadLinearProbe(string catalogPath)
    {
        using var connection = OpenRead(catalogPath);
        using var marker = connection.CreateCommand();
        marker.CommandText = "SELECT IsDefault FROM ToolTemplate WHERE Id = $id";
        marker.Parameters.AddWithValue("$id", ToolTemplate.LinearDefaultId);
        var isDefault = marker.ExecuteScalar();
        Assert.True(isDefault is not null, ToolTemplate.LinearDefaultId);
        using var count = connection.CreateCommand();
        count.CommandText = "SELECT COUNT(*) FROM ToolBag WHERE ToolId = $id";
        count.Parameters.AddWithValue("$id", ToolTemplate.LinearDefaultId);
        return (Convert.ToInt64(isDefault, CultureInfo.InvariantCulture), Convert.ToInt64(count.ExecuteScalar(), CultureInfo.InvariantCulture));
    }

    private static List<string> ReadInstanceColumns(string jobPath)
    {
        using var connection = OpenRead(jobPath);
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT name FROM pragma_table_info('GeometryInstance') ORDER BY cid";
        using var reader = command.ExecuteReader();
        var names = new List<string>();
        while (reader.Read())
            names.Add(reader.GetString(0));

        return names;
    }

    private static string Show(string name, string? formula, int places)
    {
        return ShowKind(name, formula, places, AppCatalog.TypeNumber);
    }

    private static string ShowText(string name, string? formula, int places)
    {
        return ShowKind(name, formula, places, AppCatalog.TypeText);
    }

    private static string ShowKind(string name, string? formula, int places, string type)
    {
        IReadOnlyList<(string? Name, string? Formula, string? InputUnits, string? OutputUnits, string? Type, int DecimalPlaces)> rows =
            new (string?, string?, string?, string?, string?, int)[]
            {
                (name, formula, "", "", type, places)
            };
        var results = FormulaMath.Results(rows, GeometryPrimitive.Target.Empty, "");
        return results[name];
    }

    private static List<PropertyRecord> Definitions(string catalogPath)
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

    private static PropertyRecord RequireDefinition(string catalogPath, string group, string label)
    {
        foreach (var row in new AppCatalog(catalogPath).ReadTypeProperties(TypeFor(group)))
        {
            if (string.Equals(row.Group, group, StringComparison.Ordinal)
                && string.Equals(row.Name, label, StringComparison.Ordinal))
                return row;
        }

        throw new InvalidOperationException(label);
    }

    private static PropertyRecord RequireBag(string catalogPath, string toolId, string label)
    {
        foreach (var row in new AppCatalog(catalogPath).ReadToolBag(toolId))
        {
            if (string.Equals(row.Name, label, StringComparison.Ordinal))
                return row;
        }

        throw new InvalidOperationException(label);
    }

    private static void SaveStored(string catalogPath, string toolId, string group, string label, Action<PropertyRecord> edit)
    {
        var catalog = new AppCatalog(catalogPath);
        var stored = string.Equals(toolId, ToolTemplate.LinearDefaultId, StringComparison.Ordinal)
            ? catalog.ReadTypeProperties(ToolTemplate.LinearKind)
            : catalog.ReadToolBag(toolId);
        var drafts = new List<PropertyDraft>();
        var found = false;
        foreach (var item in stored)
        {
            var row = Copy(item);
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

    private static string TypeFor(string group)
    {
        if (string.Equals(group, "_Job", StringComparison.Ordinal))
            return "Job";

        if (string.Equals(group, "_Assembly", StringComparison.Ordinal))
            return "Assembly";

        if (string.Equals(group, "_Part", StringComparison.Ordinal))
            return "Part";

        if (string.Equals(group, "_Area", StringComparison.Ordinal))
            return "Area";

        if (string.Equals(group, "_Count", StringComparison.Ordinal))
            return "Count";

        if (string.Equals(group, "_Segment", StringComparison.Ordinal))
            return "Segment";

        return ToolTemplate.LinearKind;
    }

    private static void CreateAgedBag(string jobPath)
    {
        using var connection = OpenFile(jobPath);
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

    private static long AgedPlaces(string jobPath)
    {
        using var connection = OpenRead(jobPath);
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT DecimalPlaces FROM GeometryBag WHERE InstanceId = 'aged' AND Name = 'Qty'";
        return (long)command.ExecuteScalar()!;
    }

    private static SqliteConnection OpenFile(string path)
    {
        var connection = new SqliteConnection(FileConnection(path, SqliteOpenMode.ReadWriteCreate));
        connection.Open();
        return connection;
    }

    private static SqliteConnection OpenRead(string path)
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
