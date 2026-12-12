using Workbench.Data;
using Workbench.Domain;
using Workbench.Tests.Support;
using Xunit;

namespace Workbench.Tests.Data.Property;

public static class SaveToolTypeTests
{
    [Fact]
    public static void SaveToolRejectsAnUnknownTypeAndLeavesStoredRowsUnchanged()
    {
        using var workspace = new TempWorkspace("planrabbit-savetool-type-");
        var catalogPath = Path.Combine(workspace.Root, "catalog.sqlite");
        TempCatalog.CreateCurrent(catalogPath);
        var catalog = new AppCatalog(catalogPath);
        var tool = catalog.CopyLinear(new Dictionary<string, string>
        {
            [AppCatalog.ScaffoldName] = "Type Tool"
        });
        var before = BagAssert.Snapshot(catalog.ReadToolBag(tool.Id));
        var grid = catalog.ReadFormGrid(tool.Id);
        var drafts = new List<PropertyDraft>();
        foreach (var item in BagAssert.Snapshot(before))
        {
            drafts.Add(new PropertyDraft
            {
                Origin = item.Name ?? "",
                Row = item
            });
        }

        Assert.NotEmpty(drafts);
        Assert.True(drafts[0].Origin.Length > 0);
        drafts[0].Row.Type = "bool";
        var rejected = Assert.Throws<InvalidOperationException>(() =>
            catalog.SaveTool(new ToolTemplate { Id = tool.Id }, drafts, "changed-width", "changed-height"));
        Assert.Equal("The value was not saved.", rejected.Message);

        var saved = catalog.ReadToolBag(tool.Id);
        Assert.Equal(BagAssert.Describe(before), BagAssert.Describe(saved));
        var afterGrid = catalog.ReadFormGrid(tool.Id);
        Assert.Equal(grid.Width, afterGrid.Width);
        Assert.Equal(grid.Height, afterGrid.Height);
    }
}
