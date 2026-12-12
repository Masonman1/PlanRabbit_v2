using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Tests.Support;

public sealed class PropertyLayerSetup
{
    public const string DefaultInstanceId = "default-instance";

    public const string CustomInstanceId = "custom-instance";

    public const string PageId = "page-1";

    public const string DefaultInstanceName = "Default Takeoff";

    public const string DefaultInstanceColor = "#112233";

    public const string CustomInstanceName = "Custom Takeoff";

    public const string CustomInstanceColor = "#445566";

    public const string CustomToolName = "Custom Linear";

    public const string BagLabel = "Description";

    public const string DefaultGroup = "_Item";

    public const string DefaultLabel = "Item #";

    public const string ToolLabel = "Cost Code";

    public const string InstanceFormula = "instance-edit";

    public const string DefaultFormula = "default-edit";

    public const string ToolFormula = "tool-edit";

    public static readonly string[] Primitives = { "!LinearTotal", "!PointCount", "!SegmentCount" };

    public PropertyLayerSetup(string root)
    {
        CatalogPath = Path.Combine(root, "catalog.sqlite");
        JobFolder = TempJob.CreateFolder(root);
        JobPath = TempJob.DatabasePath(JobFolder);
        TempCatalog.CreateCurrent(CatalogPath);
    }

    public string CatalogPath { get; }

    public string JobFolder { get; }

    public string JobPath { get; }

    public string CustomToolId { get; private set; } = "";

    public string CustomKind { get; private set; } = "";

    public void ApplyAll()
    {
        CopyLinear();
        WriteDefaultInstance();
        WriteCustomInstance();
        WriteDefaultSection();
        WriteCustomDescription();
        SaveDefaultFormula();
        SaveToolFormula();
    }

    public void CopyLinear()
    {
        var tool = new AppCatalog(CatalogPath).CopyLinear(new Dictionary<string, string>
        {
            [AppCatalog.ScaffoldName] = CustomToolName
        });
        CustomToolId = tool.Id;
        CustomKind = tool.Kind;
    }

    public void WriteDefaultInstance()
    {
        var store = new GeometryStore(JobPath);
        var instance = DefaultInstance();
        store.WriteInstance(
            instance,
            DefaultInstanceName,
            DefaultInstanceColor,
            store.ReadInstanceSeed(instance, new AppCatalog(CatalogPath)));
    }

    public void WriteCustomInstance()
    {
        var store = new GeometryStore(JobPath);
        var instance = CustomInstance();
        store.WriteInstance(
            instance,
            CustomInstanceName,
            CustomInstanceColor,
            store.ReadInstanceSeed(instance, new AppCatalog(CatalogPath)));
    }

    public void WriteDefaultSection()
    {
        TempJob.InsertPage(JobPath, PageId);
        var section = new GeometrySection { PageId = PageId };
        section.Points.Add(new GeometryPoint(0, 0, 0, 0));
        section.Points.Add(new GeometryPoint(0, 1, 10, 0));
        new GeometryStore(JobPath).WriteSection(DefaultInstance(), section, null);
    }

    public void WriteCustomDescription()
    {
        new GeometryStore(JobPath).WriteInstanceBag(
            CustomInstanceId,
            new Dictionary<string, string> { [BagLabel] = InstanceFormula });
    }

    public void SaveDefaultFormula()
    {
        TempCatalog.SaveStored(
            CatalogPath,
            ToolTemplate.LinearDefaultId,
            DefaultGroup,
            DefaultLabel,
            row => row.Formula = DefaultFormula);
    }

    public void SaveToolFormula()
    {
        TempCatalog.SaveStored(
            CatalogPath,
            CustomToolId,
            "",
            ToolLabel,
            row => row.Formula = ToolFormula);
    }

    public GeometryInstance DefaultInstance()
    {
        return new GeometryInstance
        {
            Id = DefaultInstanceId,
            ToolId = ToolTemplate.LinearDefaultId,
            Type = ToolTemplate.LinearKind
        };
    }

    public GeometryInstance CustomInstance()
    {
        return new GeometryInstance
        {
            Id = CustomInstanceId,
            ToolId = CustomToolId,
            Type = ToolTemplate.LinearKind
        };
    }
}
