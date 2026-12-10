using Workbench.Data;

namespace Workbench.Raster;

public static class Program
{
    public static int Main(string[] args)
    {
        return Ingest.ExecuteRaster(args);
    }
}
