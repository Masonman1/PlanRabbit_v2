using Workbench.Editor;
using Xunit;

namespace Workbench.Tests.Data.Property;

public static class PropertyRowCommandTests
{
    [Fact]
    public static void InstanceRefusesASelectedEditAndDeveloperAndCustomToolAllowIt()
    {
        Assert.False(PropertyRowCommands.AllowEdit(
            PropertySurface.Instance,
            new PropertyCommandRow { Name = "Qty", Selected = true }));
        Assert.True(PropertyRowCommands.AllowEdit(
            PropertySurface.Developer,
            new PropertyCommandRow { Name = "Qty", Selected = true }));
        Assert.True(PropertyRowCommands.AllowEdit(
            PropertySurface.CustomTool,
            new PropertyCommandRow { Name = "Qty", Selected = true }));
    }
}
