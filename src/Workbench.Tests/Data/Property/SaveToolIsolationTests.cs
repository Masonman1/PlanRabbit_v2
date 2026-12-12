using Workbench.Data;
using Workbench.Domain;
using Workbench.Tests.Support;
using Xunit;

namespace Workbench.Tests.Data.Property;

public static class SaveToolIsolationTests
{
    [Fact]
    public static void SaveToolCustomInsertsAndDeletesThatToolOnly()
    {
        using var workspace = new TempWorkspace("planrabbit-property-save-custom-");
        var catalogPath = Path.Combine(workspace.Root, "catalog.sqlite");
        TempCatalog.CreateCurrent(catalogPath);
        var catalog = new AppCatalog(catalogPath);
        var target = catalog.CopyLinear(new Dictionary<string, string>
        {
            [AppCatalog.ScaffoldName] = "Target Tool"
        });
        var other = catalog.CopyLinear(new Dictionary<string, string>
        {
            [AppCatalog.ScaffoldName] = "Other Tool"
        });
        var defaults = BagAssert.Snapshot(TempCatalog.Definitions(catalogPath));
        var otherBag = BagAssert.Snapshot(catalog.ReadToolBag(other.Id));
        var before = BagAssert.Snapshot(catalog.ReadToolBag(target.Id));
        Assert.Equal(1, CountLabel(before, "Qty"));
        var keptName = BagAssert.RequireLabel(before, "", "Name").Formula;

        var drafts = DraftsOf(before);
        drafts.RemoveAll(draft => string.Equals(draft.Origin, "Qty", StringComparison.Ordinal));
        drafts.Add(new PropertyDraft
        {
            Origin = "",
            Row = Added("", "Added", AppCatalog.TypeNumber, "ft", 1, 0, false)
        });
        catalog.SaveTool(new ToolTemplate { Id = target.Id }, drafts, "", "");

        var saved = catalog.ReadToolBag(target.Id);
        var added = BagAssert.RequireLabel(saved, "", "Added");
        Assert.Equal("added-formula", added.Formula);
        AssertStored(added, AppCatalog.TypeNumber, 1, 0, "ft", false);
        Assert.Equal(0, CountLabel(saved, "Qty"));
        Assert.Equal(keptName, BagAssert.RequireLabel(saved, "", "Name").Formula);
        Assert.Equal(before.Count, saved.Count);
        Assert.Equal(BagAssert.Describe(ExceptLabel(before, "Qty")), BagAssert.Describe(ExceptLabel(saved, "Added")));
        Assert.Equal(BagAssert.Describe(defaults), BagAssert.Describe(TempCatalog.Definitions(catalogPath)));
        Assert.Equal(BagAssert.Describe(otherBag), BagAssert.Describe(catalog.ReadToolBag(other.Id)));
        BagAssert.RequireLabel(TempCatalog.Definitions(catalogPath), "_Item", "Qty");
        BagAssert.RequireLabel(catalog.ReadToolBag(other.Id), "", "Qty");
    }

    [Fact]
    public static void SaveToolDefaultInsertsAndDeletesInsideTypeGroups()
    {
        using var workspace = new TempWorkspace("planrabbit-property-save-default-");
        var catalogPath = Path.Combine(workspace.Root, "catalog.sqlite");
        TempCatalog.CreateCurrent(catalogPath);
        var catalog = new AppCatalog(catalogPath);
        var other = catalog.CopyLinear(new Dictionary<string, string>
        {
            [AppCatalog.ScaffoldName] = "Other Tool"
        });
        var otherBag = BagAssert.Snapshot(catalog.ReadToolBag(other.Id));
        var definitions = BagAssert.Snapshot(TempCatalog.Definitions(catalogPath));
        var outside = OutsideLinearGroups(definitions);
        Assert.NotEmpty(outside);
        var outsideRow = outside[0];
        var before = BagAssert.Snapshot(catalog.ReadTypeProperties(ToolTemplate.LinearKind));
        Assert.Equal(1, CountLabel(before, "Qty"));
        var keptName = BagAssert.RequireLabel(before, "_Item", "Name").Formula;

        var drafts = DraftsOf(before);
        drafts.RemoveAll(draft => string.Equals(draft.Origin, "Qty", StringComparison.Ordinal));
        drafts.Add(new PropertyDraft
        {
            Origin = "",
            Row = Added("_Item", "Added", AppCatalog.TypeText, "ea", 3, 1, true)
        });
        catalog.SaveTool(new ToolTemplate { Id = ToolTemplate.LinearDefaultId }, drafts, "", "");

        var saved = catalog.ReadTypeProperties(ToolTemplate.LinearKind);
        var added = BagAssert.RequireLabel(saved, "_Item", "Added");
        Assert.Equal("added-formula", added.Formula);
        AssertStored(added, AppCatalog.TypeText, 3, 1, "ea", true);
        Assert.Equal(0, CountLabel(saved, "Qty"));
        Assert.Equal(keptName, BagAssert.RequireLabel(saved, "_Item", "Name").Formula);
        Assert.Equal(before.Count, saved.Count);
        Assert.Equal(BagAssert.Describe(ExceptLabel(before, "Qty")), BagAssert.Describe(ExceptLabel(saved, "Added")));
        var after = TempCatalog.Definitions(catalogPath);
        Assert.Equal(BagAssert.Describe(outside), BagAssert.Describe(OutsideLinearGroups(after)));
        Assert.Equal(outsideRow.Formula, BagAssert.RequireLabel(after, outsideRow.Group, outsideRow.Name).Formula);
        Assert.Equal(BagAssert.Describe(otherBag), BagAssert.Describe(catalog.ReadToolBag(other.Id)));
        BagAssert.RequireLabel(catalog.ReadToolBag(other.Id), "", "Qty");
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

    private static void AssertStored(
        PropertyRecord row,
        string type,
        int decimalPlaces,
        int hidden,
        string units,
        bool locked)
    {
        Assert.Equal(type, row.Type);
        Assert.Equal(decimalPlaces, row.DecimalPlaces);
        Assert.Equal(hidden, row.Hidden);
        Assert.Equal(units, row.Units);
        Assert.Equal(locked, row.Locked);
    }

    private static List<PropertyDraft> DraftsOf(IReadOnlyList<PropertyRecord> stored)
    {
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

    private static int CountLabel(IReadOnlyList<PropertyRecord> rows, string label)
    {
        var count = 0;
        foreach (var row in rows)
        {
            if (string.Equals(row.Name, label, StringComparison.Ordinal))
                count++;
        }

        return count;
    }

    private static List<PropertyRecord> ExceptLabel(IReadOnlyList<PropertyRecord> rows, string label)
    {
        var copy = new List<PropertyRecord>();
        foreach (var row in rows)
        {
            if (!string.Equals(row.Name, label, StringComparison.Ordinal))
                copy.Add(row);
        }

        return copy;
    }

    private static List<PropertyRecord> OutsideLinearGroups(IReadOnlyList<PropertyRecord> rows)
    {
        var groups = AppCatalog.GroupsForType(ToolTemplate.LinearKind);
        var copy = new List<PropertyRecord>();
        foreach (var row in rows)
        {
            var inside = false;
            foreach (var group in groups)
            {
                if (string.Equals(row.Group, group, StringComparison.Ordinal))
                {
                    inside = true;
                    break;
                }
            }

            if (!inside)
                copy.Add(row);
        }

        return copy;
    }
}
