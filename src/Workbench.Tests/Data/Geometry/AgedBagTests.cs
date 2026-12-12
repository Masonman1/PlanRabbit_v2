using Workbench.Data;
using Workbench.Tests.Support;
using Xunit;

namespace Workbench.Tests.Data.Geometry;

public static class AgedBagTests
{
    [Fact]
    public static void MissingTypeAndDecimalPlacesReadAsNumberTextAndZeroUntilTypeIsWritten()
    {
        using var workspace = new TempWorkspace("planrabbit-places-");
        var aged = Path.Combine(workspace.Root, "aged", "project.sqlite");
        Directory.CreateDirectory(Path.GetDirectoryName(aged)!);
        TempJob.CreateAgedBag(aged);
        Assert.Equal(0, new GeometryStore(aged).ReadInstanceProperty("aged", "Qty")!.DecimalPlaces);
        Assert.Equal(AppCatalog.TypeNumber, new GeometryStore(aged).ReadInstanceProperty("aged", "Qty")!.Type);
        Assert.Equal(AppCatalog.TypeText, new GeometryStore(aged).ReadInstanceProperty("aged", "Name")!.Type);
        Assert.Equal(0L, AgedPlaces(aged));
        using (var connection = TempCatalog.OpenFile(aged))
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "UPDATE GeometryBag SET Type = $type WHERE InstanceId = 'aged' AND Name = 'Name'";
            command.Parameters.AddWithValue("$type", AppCatalog.TypeColor);
            command.ExecuteNonQuery();
        }

        Assert.Equal(AppCatalog.TypeColor, new GeometryStore(aged).ReadInstanceProperty("aged", "Name")!.Type);
    }

    private static long AgedPlaces(string jobPath)
    {
        using var connection = TempCatalog.OpenRead(jobPath);
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT DecimalPlaces FROM GeometryBag WHERE InstanceId = 'aged' AND Name = 'Qty'";
        return (long)command.ExecuteScalar()!;
    }
}
