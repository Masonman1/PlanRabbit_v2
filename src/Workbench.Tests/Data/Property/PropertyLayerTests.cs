using System.Globalization;
using Microsoft.Data.Sqlite;
using Workbench.Data;
using Workbench.Domain;
using Workbench.Tests.Support;
using Xunit;

namespace Workbench.Tests.Data.Property;

public static class PropertyLayerTests
{
    [Fact]
    public static void CopyLinearLeavesTheDefaultTemplateAndTypeDefinitionsUntouched()
    {
        using var workspace = new TempWorkspace("planrabbit-invariants-");
        var layer = new PropertyLayerSetup(workspace.Root);
        var seeded = BagAssert.Snapshot(TempCatalog.Definitions(layer.CatalogPath));
        Assert.NotEmpty(seeded);
        AssertLinearUntouched(layer.CatalogPath);
        Assert.False(new AppCatalog(layer.CatalogPath).CustomToolBag(ToolTemplate.LinearDefaultId));
        Assert.Equal("Linear", new AppCatalog(layer.CatalogPath).ReadItemName(ToolTemplate.LinearDefaultId));

        var typeRows = BagAssert.Snapshot(new AppCatalog(layer.CatalogPath).ReadTypeProperties(ToolTemplate.LinearKind));
        BagAssert.RequireLabel(typeRows, PropertyLayerSetup.DefaultGroup, AppCatalog.ScaffoldName);
        BagAssert.RequireLabel(typeRows, PropertyLayerSetup.DefaultGroup, AppCatalog.ScaffoldColor);
        BagAssert.RequireLabel(typeRows, PropertyLayerSetup.DefaultGroup, PropertyLayerSetup.BagLabel);
        BagAssert.RequireLabel(typeRows, PropertyLayerSetup.DefaultGroup, PropertyLayerSetup.DefaultLabel);
        BagAssert.RequireLabel(typeRows, PropertyLayerSetup.DefaultGroup, PropertyLayerSetup.ToolLabel);
        foreach (var name in PropertyLayerSetup.Primitives)
            BagAssert.RequireLabel(typeRows, "_Takeoff Item", name);

        layer.CopyLinear();
        Assert.Equal(BagAssert.Describe(seeded), BagAssert.Describe(TempCatalog.Definitions(layer.CatalogPath)));
        Assert.True(new AppCatalog(layer.CatalogPath).CustomToolBag(layer.CustomToolId));
        Assert.Equal(PropertyLayerSetup.CustomToolName, new AppCatalog(layer.CatalogPath).ReadItemName(layer.CustomToolId));
        Assert.Equal(
            PropertyLayerSetup.CustomToolName,
            BagAssert.RequireLabel(new AppCatalog(layer.CatalogPath).ReadToolBag(layer.CustomToolId), "", AppCatalog.ScaffoldName).Formula);
        var toolBag = BagAssert.Snapshot(new AppCatalog(layer.CatalogPath).ReadToolBag(layer.CustomToolId));
        BagAssert.AssertToolBagMatchesType(typeRows, toolBag, PropertyLayerSetup.CustomToolName);
        AssertLinearUntouched(layer.CatalogPath);
    }

    [Fact]
    public static void DefaultInstanceCopiesTheTypeBag()
    {
        using var workspace = new TempWorkspace("planrabbit-invariants-");
        var layer = new PropertyLayerSetup(workspace.Root);
        var seeded = BagAssert.Snapshot(TempCatalog.Definitions(layer.CatalogPath));
        layer.CopyLinear();
        var typeRows = BagAssert.Snapshot(new AppCatalog(layer.CatalogPath).ReadTypeProperties(ToolTemplate.LinearKind));
        var toolBag = BagAssert.Snapshot(new AppCatalog(layer.CatalogPath).ReadToolBag(layer.CustomToolId));
        layer.WriteDefaultInstance();
        BagAssert.AssertGeometryCopy(
            typeRows,
            new GeometryStore(layer.JobPath).ReadInstanceProperties(PropertyLayerSetup.DefaultInstanceId),
            PropertyLayerSetup.DefaultInstanceName,
            PropertyLayerSetup.DefaultInstanceColor,
            PropertyLayerSetup.Primitives);
        Assert.Equal(BagAssert.Describe(seeded), BagAssert.Describe(TempCatalog.Definitions(layer.CatalogPath)));
        Assert.Equal(BagAssert.Describe(toolBag), BagAssert.Describe(new AppCatalog(layer.CatalogPath).ReadToolBag(layer.CustomToolId)));
        AssertLinearUntouched(layer.CatalogPath);
        AssertNameAndColor(layer, PropertyLayerSetup.DefaultInstanceId, PropertyLayerSetup.DefaultInstanceName, PropertyLayerSetup.DefaultInstanceColor);
    }

    [Fact]
    public static void CustomInstanceCopiesTheToolBag()
    {
        using var workspace = new TempWorkspace("planrabbit-invariants-");
        var layer = new PropertyLayerSetup(workspace.Root);
        var seeded = BagAssert.Snapshot(TempCatalog.Definitions(layer.CatalogPath));
        layer.CopyLinear();
        var toolBag = BagAssert.Snapshot(new AppCatalog(layer.CatalogPath).ReadToolBag(layer.CustomToolId));
        layer.WriteDefaultInstance();
        layer.WriteCustomInstance();
        BagAssert.AssertGeometryCopy(
            toolBag,
            new GeometryStore(layer.JobPath).ReadInstanceProperties(PropertyLayerSetup.CustomInstanceId),
            PropertyLayerSetup.CustomInstanceName,
            PropertyLayerSetup.CustomInstanceColor,
            PropertyLayerSetup.Primitives);
        Assert.Equal(BagAssert.Describe(seeded), BagAssert.Describe(TempCatalog.Definitions(layer.CatalogPath)));
        Assert.Equal(BagAssert.Describe(toolBag), BagAssert.Describe(new AppCatalog(layer.CatalogPath).ReadToolBag(layer.CustomToolId)));
        AssertLinearUntouched(layer.CatalogPath);
        AssertNameAndColor(layer, PropertyLayerSetup.CustomInstanceId, PropertyLayerSetup.CustomInstanceName, PropertyLayerSetup.CustomInstanceColor);
    }

    [Fact]
    public static void WritingAnInstanceBagChangesOnlyThatInstance()
    {
        using var workspace = new TempWorkspace("planrabbit-invariants-");
        var layer = new PropertyLayerSetup(workspace.Root);
        var seeded = BagAssert.Snapshot(TempCatalog.Definitions(layer.CatalogPath));
        layer.CopyLinear();
        var toolBag = BagAssert.Snapshot(new AppCatalog(layer.CatalogPath).ReadToolBag(layer.CustomToolId));
        layer.WriteDefaultInstance();
        layer.WriteCustomInstance();
        layer.WriteDefaultSection();
        var defaultBag = BagAssert.Snapshot(new GeometryStore(layer.JobPath).ReadInstanceProperties(PropertyLayerSetup.DefaultInstanceId));
        var customBag = BagAssert.Snapshot(new GeometryStore(layer.JobPath).ReadInstanceProperties(PropertyLayerSetup.CustomInstanceId));
        layer.WriteCustomDescription();
        Assert.Equal(
            BagAssert.Describe(BagAssert.WithFormula(customBag, "", PropertyLayerSetup.BagLabel, PropertyLayerSetup.InstanceFormula)),
            BagAssert.Describe(new GeometryStore(layer.JobPath).ReadInstanceProperties(PropertyLayerSetup.CustomInstanceId)));
        Assert.Equal(BagAssert.Describe(defaultBag), BagAssert.Describe(new GeometryStore(layer.JobPath).ReadInstanceProperties(PropertyLayerSetup.DefaultInstanceId)));
        Assert.Equal(BagAssert.Describe(toolBag), BagAssert.Describe(new AppCatalog(layer.CatalogPath).ReadToolBag(layer.CustomToolId)));
        Assert.Equal(BagAssert.Describe(seeded), BagAssert.Describe(TempCatalog.Definitions(layer.CatalogPath)));
        AssertLinearUntouched(layer.CatalogPath);
        AssertIdentities(layer);
    }

    [Fact]
    public static void SavingTheDefaultPropertyDoesNotRewriteCopiedBags()
    {
        using var workspace = new TempWorkspace("planrabbit-invariants-");
        var layer = new PropertyLayerSetup(workspace.Root);
        var seeded = BagAssert.Snapshot(TempCatalog.Definitions(layer.CatalogPath));
        layer.CopyLinear();
        var toolBag = BagAssert.Snapshot(new AppCatalog(layer.CatalogPath).ReadToolBag(layer.CustomToolId));
        layer.WriteDefaultInstance();
        layer.WriteCustomInstance();
        layer.WriteDefaultSection();
        var defaultBag = BagAssert.Snapshot(new GeometryStore(layer.JobPath).ReadInstanceProperties(PropertyLayerSetup.DefaultInstanceId));
        layer.WriteCustomDescription();
        var editedBag = BagAssert.Snapshot(new GeometryStore(layer.JobPath).ReadInstanceProperties(PropertyLayerSetup.CustomInstanceId));
        layer.SaveDefaultFormula();
        var editedDefaults = BagAssert.WithFormula(seeded, PropertyLayerSetup.DefaultGroup, PropertyLayerSetup.DefaultLabel, PropertyLayerSetup.DefaultFormula);
        Assert.Equal(BagAssert.Describe(editedDefaults), BagAssert.Describe(TempCatalog.Definitions(layer.CatalogPath)));
        Assert.Equal(BagAssert.Describe(defaultBag), BagAssert.Describe(new GeometryStore(layer.JobPath).ReadInstanceProperties(PropertyLayerSetup.DefaultInstanceId)));
        Assert.Equal(BagAssert.Describe(editedBag), BagAssert.Describe(new GeometryStore(layer.JobPath).ReadInstanceProperties(PropertyLayerSetup.CustomInstanceId)));
        Assert.Equal(BagAssert.Describe(toolBag), BagAssert.Describe(new AppCatalog(layer.CatalogPath).ReadToolBag(layer.CustomToolId)));
        AssertLinearUntouched(layer.CatalogPath);
        AssertIdentities(layer);
    }

    [Fact]
    public static void SavingTheCustomToolDoesNotRewriteDefinitionsOrInstanceBags()
    {
        using var workspace = new TempWorkspace("planrabbit-invariants-");
        var layer = new PropertyLayerSetup(workspace.Root);
        var seeded = BagAssert.Snapshot(TempCatalog.Definitions(layer.CatalogPath));
        layer.CopyLinear();
        var toolBag = BagAssert.Snapshot(new AppCatalog(layer.CatalogPath).ReadToolBag(layer.CustomToolId));
        layer.WriteDefaultInstance();
        layer.WriteCustomInstance();
        layer.WriteDefaultSection();
        var defaultBag = BagAssert.Snapshot(new GeometryStore(layer.JobPath).ReadInstanceProperties(PropertyLayerSetup.DefaultInstanceId));
        layer.WriteCustomDescription();
        var editedBag = BagAssert.Snapshot(new GeometryStore(layer.JobPath).ReadInstanceProperties(PropertyLayerSetup.CustomInstanceId));
        layer.SaveDefaultFormula();
        var editedDefaults = BagAssert.WithFormula(seeded, PropertyLayerSetup.DefaultGroup, PropertyLayerSetup.DefaultLabel, PropertyLayerSetup.DefaultFormula);
        layer.SaveToolFormula();
        Assert.Equal(
            BagAssert.Describe(BagAssert.WithFormula(toolBag, "", PropertyLayerSetup.ToolLabel, PropertyLayerSetup.ToolFormula)),
            BagAssert.Describe(new AppCatalog(layer.CatalogPath).ReadToolBag(layer.CustomToolId)));
        Assert.Equal(BagAssert.Describe(editedDefaults), BagAssert.Describe(TempCatalog.Definitions(layer.CatalogPath)));
        Assert.Equal(BagAssert.Describe(defaultBag), BagAssert.Describe(new GeometryStore(layer.JobPath).ReadInstanceProperties(PropertyLayerSetup.DefaultInstanceId)));
        Assert.Equal(BagAssert.Describe(editedBag), BagAssert.Describe(new GeometryStore(layer.JobPath).ReadInstanceProperties(PropertyLayerSetup.CustomInstanceId)));
        AssertLinearUntouched(layer.CatalogPath);
        AssertIdentities(layer);
    }

    [Fact]
    public static void ReopenReadsTheWrittenCatalogAndInstanceRows()
    {
        using var workspace = new TempWorkspace("planrabbit-invariants-");
        var layer = new PropertyLayerSetup(workspace.Root);
        layer.ApplyAll();
        SqliteConnection.ClearAllPools();

        AssertLinearUntouched(layer.CatalogPath);
        Assert.False(new AppCatalog(layer.CatalogPath).CustomToolBag(ToolTemplate.LinearDefaultId));
        Assert.Equal("Linear", new AppCatalog(layer.CatalogPath).ReadItemName(ToolTemplate.LinearDefaultId));
        Assert.NotEqual(ToolTemplate.LinearDefaultId, layer.CustomToolId);
        Assert.True(new AppCatalog(layer.CatalogPath).CustomToolBag(layer.CustomToolId));
        Assert.Equal(PropertyLayerSetup.CustomToolName, new AppCatalog(layer.CatalogPath).ReadItemName(layer.CustomToolId));

        var typeRows = new AppCatalog(layer.CatalogPath).ReadTypeProperties(ToolTemplate.LinearKind);
        var defaults = TempCatalog.Definitions(layer.CatalogPath);
        Assert.Equal(PropertyLayerSetup.DefaultFormula, BagAssert.RequireLabel(defaults, PropertyLayerSetup.DefaultGroup, PropertyLayerSetup.DefaultLabel).Formula);
        Assert.Equal("", BagAssert.RequireLabel(defaults, PropertyLayerSetup.DefaultGroup, PropertyLayerSetup.ToolLabel).Formula);
        Assert.Equal("", BagAssert.RequireLabel(defaults, PropertyLayerSetup.DefaultGroup, PropertyLayerSetup.BagLabel).Formula);
        BagAssert.AssertFinalGeometry(
            typeRows,
            new GeometryStore(layer.JobPath).ReadInstanceProperties(PropertyLayerSetup.DefaultInstanceId),
            PropertyLayerSetup.DefaultInstanceName,
            PropertyLayerSetup.DefaultInstanceColor,
            "",
            PropertyLayerSetup.DefaultLabel,
            PropertyLayerSetup.BagLabel,
            PropertyLayerSetup.Primitives);
        BagAssert.AssertFinalGeometry(
            typeRows,
            new GeometryStore(layer.JobPath).ReadInstanceProperties(PropertyLayerSetup.CustomInstanceId),
            PropertyLayerSetup.CustomInstanceName,
            PropertyLayerSetup.CustomInstanceColor,
            PropertyLayerSetup.InstanceFormula,
            PropertyLayerSetup.DefaultLabel,
            PropertyLayerSetup.BagLabel,
            PropertyLayerSetup.Primitives);
        BagAssert.AssertFinalToolBag(
            typeRows,
            new AppCatalog(layer.CatalogPath).ReadToolBag(layer.CustomToolId),
            PropertyLayerSetup.DefaultLabel,
            "",
            PropertyLayerSetup.ToolLabel,
            PropertyLayerSetup.ToolFormula,
            PropertyLayerSetup.CustomToolName);
        AssertNameAndColor(layer, PropertyLayerSetup.DefaultInstanceId, PropertyLayerSetup.DefaultInstanceName, PropertyLayerSetup.DefaultInstanceColor);
        AssertNameAndColor(layer, PropertyLayerSetup.CustomInstanceId, PropertyLayerSetup.CustomInstanceName, PropertyLayerSetup.CustomInstanceColor);
    }

    private static void AssertNameAndColor(PropertyLayerSetup layer, string instanceId, string name, string color)
    {
        var rows = new GeometryStore(layer.JobPath).ReadInstanceProperties(instanceId);
        Assert.Equal(name, BagAssert.RequireLabel(rows, "", AppCatalog.ScaffoldName).Formula);
        Assert.Equal(color, BagAssert.RequireLabel(rows, "", AppCatalog.ScaffoldColor).Formula);
    }

    private static void AssertIdentities(PropertyLayerSetup layer)
    {
        var instances = new GeometryStore(layer.JobPath).LoadJob();
        BagAssert.AssertIdentity(
            BagAssert.RequireInstance(instances, PropertyLayerSetup.DefaultInstanceId),
            PropertyLayerSetup.DefaultInstanceId,
            ToolTemplate.LinearDefaultId,
            ToolTemplate.LinearKind,
            1);
        BagAssert.AssertIdentity(
            BagAssert.RequireInstance(instances, PropertyLayerSetup.CustomInstanceId),
            PropertyLayerSetup.CustomInstanceId,
            layer.CustomToolId,
            ToolTemplate.LinearKind,
            0);
    }

    private static void AssertLinearUntouched(string catalogPath)
    {
        using var connection = TempCatalog.OpenRead(catalogPath);
        using var marker = connection.CreateCommand();
        marker.CommandText = "SELECT IsDefault FROM ToolTemplate WHERE Id = $id";
        marker.Parameters.AddWithValue("$id", ToolTemplate.LinearDefaultId);
        var isDefault = marker.ExecuteScalar();
        Assert.True(isDefault is not null, ToolTemplate.LinearDefaultId);
        using var count = connection.CreateCommand();
        count.CommandText = "SELECT COUNT(*) FROM ToolBag WHERE ToolId = $id";
        count.Parameters.AddWithValue("$id", ToolTemplate.LinearDefaultId);
        Assert.Equal(1L, Convert.ToInt64(isDefault, CultureInfo.InvariantCulture));
        Assert.Equal(0L, Convert.ToInt64(count.ExecuteScalar(), CultureInfo.InvariantCulture));
    }
}
