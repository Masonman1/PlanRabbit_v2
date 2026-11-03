using Workbench.Data;

namespace Workbench.Editor;

public static class RasterWorker
{
    public static bool IsRaster(string[] args)
    {
        return Ingest.IsRasterArgument(args);
    }

    public static int Run(string[] args)
    {
        return Ingest.ExecuteRaster(args);
    }
}
