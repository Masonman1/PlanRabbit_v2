using Microsoft.Data.Sqlite;
using Workbench.Data;
using Workbench.Domain;
using Workbench.Tests.Support;
using Xunit;

namespace Workbench.Tests.Data.Property;

public static class WriteInstanceMissingKeyTests
{
    [Fact]
    public static void WriteInstanceOnAMissingKeyReturnsZeroAndLeavesTheBagUnchanged()
    {
        using var workspace = new TempWorkspace("planrabbit-write-instance-missing-");
        var catalogPath = Path.Combine(workspace.Root, "catalog.sqlite");
        var jobFolder = TempJob.CreateFolder(workspace.Root);
        var jobPath = TempJob.DatabasePath(jobFolder);
        TempCatalog.CreateCurrent(catalogPath);
        var instance = new GeometryInstance
        {
            Id = "missing-instance",
            ToolId = ToolTemplate.LinearDefaultId,
            Type = ToolTemplate.LinearKind
        };
        var geometry = new GeometryStore(jobPath);
        geometry.WriteInstance(
            instance,
            "Kept Name",
            "#112233",
            geometry.ReadInstanceSeed(instance, new AppCatalog(catalogPath)));
        var before = BagAssert.Snapshot(new GeometryStore(jobPath).ReadInstanceProperties(instance.Id));
        Assert.DoesNotContain(before, row => string.Equals(row.Name, "NotInBag", StringComparison.Ordinal));
        var keptName = BagAssert.RequireLabel(before, "", AppCatalog.ScaffoldName).Formula;

        var store = new PropertyStore();
        var written = store.WriteInstance(
            new PropertyTarget
            {
                Level = PropertyLevel.Instance,
                Id = instance.Id,
                JobFolder = jobFolder
            },
            "NotInBag",
            new PropertyValue { Formula = "should-not-insert" });
        Assert.Equal(0, written);
        SqliteConnection.ClearAllPools();

        var after = new GeometryStore(jobPath).ReadInstanceProperties(instance.Id);
        Assert.Equal(BagAssert.Describe(before), BagAssert.Describe(after));
        Assert.DoesNotContain(after, row => string.Equals(row.Name, "NotInBag", StringComparison.Ordinal));
        Assert.Equal(keptName, BagAssert.RequireLabel(after, "", AppCatalog.ScaffoldName).Formula);
        Assert.Equal("Kept Name", keptName);
    }
}
