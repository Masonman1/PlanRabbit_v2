using Microsoft.Data.Sqlite;
using Workbench.Data;
using Workbench.Domain;
using Workbench.Tests.Support;
using Xunit;

namespace Workbench.Tests.Data.Property;

public static class DecimalPlacesCopyTests
{
    [Fact]
    public static void DecimalPlacesAndTypeCopyOnceAndStayOnLaterEdits()
    {
        using var workspace = new TempWorkspace("planrabbit-places-");
        var catalogPath = Path.Combine(workspace.Root, "catalog.sqlite");
        var jobFolder = TempJob.CreateFolder(workspace.Root);
        var jobPath = TempJob.DatabasePath(jobFolder);
        TempCatalog.CreateCurrent(catalogPath);
        Assert.NotEmpty(TempCatalog.Definitions(catalogPath));
        TempCatalog.SaveStored(catalogPath, ToolTemplate.LinearDefaultId, "_Item", "Qty", row =>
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

        TempCatalog.SaveStored(catalogPath, ToolTemplate.LinearDefaultId, "_Item", "Qty", row =>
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
    }

    private static PropertyRecord RequireDefinition(string catalogPath, string group, string label)
    {
        foreach (var row in new AppCatalog(catalogPath).ReadTypeProperties(ToolTemplate.LinearKind))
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
}
