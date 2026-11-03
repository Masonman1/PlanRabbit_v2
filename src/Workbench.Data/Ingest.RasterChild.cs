using System.Globalization;

namespace Workbench.Data;

public static partial class Ingest
{
    private const string RasterArgument = "raster";

    private const int RasterArgCount = 8;

    public static int ExecuteRaster(string[] args)
    {
        string? resultPath = null;
        try
        {
            var request = ParseRaster(args);
            resultPath = request.ResultPath;
            var photometric = WritePage(request.JobPath, request.SourcePath, request.Page, request.TiffPath);
            File.WriteAllText(resultPath, photometric);
            return 0;
        }
        catch (Exception error)
        {
            if (!string.IsNullOrEmpty(resultPath))
            {
                try
                {
                    File.WriteAllText(resultPath, error.Message);
                }
                catch (Exception writeError) when (writeError is IOException or UnauthorizedAccessException)
                {
                }
            }

            return 1;
        }
    }

    private static string RasterExecutable()
    {
        var location = typeof(Ingest).Assembly.Location;
        var directory = Path.GetDirectoryName(location);
        if (string.IsNullOrEmpty(directory))
            throw new FileNotFoundException("Raster executable was not found.");

        var executable = Path.Combine(directory, "Workbench.Raster.exe");
        if (!File.Exists(executable))
            throw new FileNotFoundException("Raster executable was not found.", executable);

        return executable;
    }

    private readonly record struct RasterRequest(
        string JobPath,
        string SourcePath,
        SourcePage Page,
        string TiffPath,
        string ResultPath);

    private static string[] ArgumentsFor(RasterRequest request)
    {
        return new[]
        {
            RasterArgument,
            request.JobPath,
            request.SourcePath,
            request.Page.Number.ToString(CultureInfo.InvariantCulture),
            request.Page.WidthPoints.ToString("R", CultureInfo.InvariantCulture),
            request.Page.HeightPoints.ToString("R", CultureInfo.InvariantCulture),
            request.TiffPath,
            request.ResultPath
        };
    }

    private static RasterRequest ParseRaster(string[] args)
    {
        if (args.Length != RasterArgCount || !string.Equals(args[0], RasterArgument, StringComparison.Ordinal))
            throw new InvalidOperationException("Raster arguments are incomplete.");

        return new RasterRequest(
            args[1],
            args[2],
            new SourcePage(
                int.Parse(args[3], NumberStyles.Integer, CultureInfo.InvariantCulture),
                double.Parse(args[4], NumberStyles.Float, CultureInfo.InvariantCulture),
                double.Parse(args[5], NumberStyles.Float, CultureInfo.InvariantCulture)),
            args[6],
            args[7]);
    }
}
