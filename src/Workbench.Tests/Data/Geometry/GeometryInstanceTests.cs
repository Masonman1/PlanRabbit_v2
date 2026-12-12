using Microsoft.Data.Sqlite;
using Workbench.Data;
using Workbench.Domain;
using Workbench.Tests.Support;
using Xunit;

namespace Workbench.Tests.Data.Geometry;

public static class GeometryInstanceTests
{
    [Fact]
    public static void StoredColumnsAreIdToolIdAndType()
    {
        using var workspace = new TempWorkspace("planrabbit-invariants-");
        var layer = new PropertyLayerSetup(workspace.Root);
        layer.CopyLinear();
        layer.WriteDefaultInstance();
        layer.WriteCustomInstance();
        Assert.Equal(new[] { "Id", "ToolId", "Type" }, ReadInstanceColumns(layer.JobPath));
    }

    [Fact]
    public static void PublicShapeIsIdSectionsToolIdAndType()
    {
        var names = new List<string>();
        foreach (var property in typeof(GeometryInstance).GetProperties())
            names.Add(property.Name);

        names.Sort(StringComparer.Ordinal);
        Assert.Equal(new[] { "Id", "Sections", "ToolId", "Type" }, names);
    }

    [Fact]
    public static void NewInstancesHaveNoSections()
    {
        using var workspace = new TempWorkspace("planrabbit-invariants-");
        var layer = new PropertyLayerSetup(workspace.Root);
        layer.CopyLinear();
        layer.WriteDefaultInstance();
        layer.WriteCustomInstance();
        var created = new GeometryStore(layer.JobPath).LoadJob();
        Assert.Equal(2, created.Count);
        BagAssert.AssertIdentity(
            BagAssert.RequireInstance(created, PropertyLayerSetup.DefaultInstanceId),
            PropertyLayerSetup.DefaultInstanceId,
            ToolTemplate.LinearDefaultId,
            ToolTemplate.LinearKind,
            0);
        BagAssert.AssertIdentity(
            BagAssert.RequireInstance(created, PropertyLayerSetup.CustomInstanceId),
            PropertyLayerSetup.CustomInstanceId,
            layer.CustomToolId,
            layer.CustomKind,
            0);
    }

    [Fact]
    public static void WriteSectionStoresThePageAndPointsOnThatInstanceOnly()
    {
        using var workspace = new TempWorkspace("planrabbit-invariants-");
        var layer = new PropertyLayerSetup(workspace.Root);
        layer.CopyLinear();
        layer.WriteDefaultInstance();
        layer.WriteCustomInstance();
        layer.WriteDefaultSection();
        var drawn = new GeometryStore(layer.JobPath).LoadJob();
        var drawnDefault = BagAssert.RequireInstance(drawn, PropertyLayerSetup.DefaultInstanceId);
        var drawnCustom = BagAssert.RequireInstance(drawn, PropertyLayerSetup.CustomInstanceId);
        var drawnSection = Assert.Single(drawnDefault.Sections);
        Assert.Equal(PropertyLayerSetup.PageId, drawnSection.PageId);
        Assert.Equal(2, drawnSection.Points.Count);
        Assert.Empty(drawnCustom.Sections);
    }

    [Fact]
    public static void PrimitivesReadTheWrittenSectionAndStayZeroElsewhere()
    {
        AssertPrimitivesZero(null);
        using var workspace = new TempWorkspace("planrabbit-invariants-");
        var layer = new PropertyLayerSetup(workspace.Root);
        layer.CopyLinear();
        layer.WriteDefaultInstance();
        layer.WriteCustomInstance();
        var created = new GeometryStore(layer.JobPath).LoadJob();
        AssertPrimitivesZero(BagAssert.RequireInstance(created, PropertyLayerSetup.DefaultInstanceId));
        AssertPrimitivesZero(BagAssert.RequireInstance(created, PropertyLayerSetup.CustomInstanceId));
        AssertPrimitivesZero(null);
        layer.WriteDefaultSection();
        var drawn = new GeometryStore(layer.JobPath).LoadJob();
        var drawnDefault = BagAssert.RequireInstance(drawn, PropertyLayerSetup.DefaultInstanceId);
        var drawnCustom = BagAssert.RequireInstance(drawn, PropertyLayerSetup.CustomInstanceId);
        var drawnSection = Assert.Single(drawnDefault.Sections);
        var drawnTarget = GeometryPrimitive.Target.Instance(drawnDefault);
        Assert.Equal(2, GeometryPrimitive.Value(drawnTarget, GeometryPrimitive.PointCount));
        Assert.Equal(1, GeometryPrimitive.Value(drawnTarget, GeometryPrimitive.SegmentCount));
        Assert.Equal(drawnSection.Length, GeometryPrimitive.Value(drawnTarget, GeometryPrimitive.LinearTotal));
        AssertPrimitivesZero(drawnCustom);
        AssertPrimitivesZero(null);
    }

    [Fact]
    public static void ReopenReadsTheWrittenSectionAndColumns()
    {
        using var workspace = new TempWorkspace("planrabbit-invariants-");
        var layer = new PropertyLayerSetup(workspace.Root);
        layer.ApplyAll();
        SqliteConnection.ClearAllPools();

        Assert.Equal(new[] { "Id", "ToolId", "Type" }, ReadInstanceColumns(layer.JobPath));
        var instances = new GeometryStore(layer.JobPath).LoadJob();
        Assert.Equal(2, instances.Count);
        var defaultInstance = BagAssert.RequireInstance(instances, PropertyLayerSetup.DefaultInstanceId);
        var customInstance = BagAssert.RequireInstance(instances, PropertyLayerSetup.CustomInstanceId);
        BagAssert.AssertIdentity(
            defaultInstance,
            PropertyLayerSetup.DefaultInstanceId,
            ToolTemplate.LinearDefaultId,
            ToolTemplate.LinearKind,
            1);
        var section = Assert.Single(defaultInstance.Sections);
        Assert.Equal(PropertyLayerSetup.PageId, section.PageId);
        Assert.Equal(2, section.Points.Count);
        BagAssert.AssertIdentity(
            customInstance,
            PropertyLayerSetup.CustomInstanceId,
            layer.CustomToolId,
            ToolTemplate.LinearKind,
            0);
        Assert.NotEqual(ToolTemplate.LinearDefaultId, customInstance.ToolId);
        AssertPrimitivesZero(null);
        AssertPrimitivesZero(customInstance);
        var storedTarget = GeometryPrimitive.Target.Instance(defaultInstance);
        Assert.Equal(2, GeometryPrimitive.Value(storedTarget, GeometryPrimitive.PointCount));
        Assert.Equal(1, GeometryPrimitive.Value(storedTarget, GeometryPrimitive.SegmentCount));
        Assert.Equal(section.Length, GeometryPrimitive.Value(storedTarget, GeometryPrimitive.LinearTotal));
    }

    private static void AssertPrimitivesZero(GeometryInstance? instance)
    {
        var target = instance is null
            ? GeometryPrimitive.Target.Empty
            : GeometryPrimitive.Target.Instance(instance);
        foreach (var name in PropertyLayerSetup.Primitives)
            Assert.Equal(0, GeometryPrimitive.Value(target, name));
    }

    private static List<string> ReadInstanceColumns(string jobPath)
    {
        using var connection = TempCatalog.OpenRead(jobPath);
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT name FROM pragma_table_info('GeometryInstance') ORDER BY cid";
        using var reader = command.ExecuteReader();
        var names = new List<string>();
        while (reader.Read())
            names.Add(reader.GetString(0));

        return names;
    }
}
