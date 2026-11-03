using System.Diagnostics;
using System.Globalization;

namespace Workbench.Data;

public static partial class Ingest
{
    private const long ParallelByteBudget = (long)(1.5 * 1024 * 1024 * 1024);
    private const int ParallelWorkerLimit = 4;
    private const int RasterBytesPerPixel = 4;
    private const string RasterArgument = "raster";
    private const int RasterArgCount = 8;

    private static List<PageRow> WriteParallel(
        string jobPath,
        string pagesDirectory,
        string sourcePath,
        string? planTitle,
        string stem,
        IReadOnlyList<SourcePage> sourcePages,
        List<string> createdTiffs,
        Action<string>? onPage)
    {
        var rows = new PageRow[sourcePages.Count];
        var degree = ParallelCap(sourcePages);
        onPage?.Invoke(degree.ToString(CultureInfo.InvariantCulture));
        var executable = sourcePages.Count == 0 ? "" : RasterExecutable();
        Parallel.For(
            0,
            sourcePages.Count,
            new ParallelOptions { MaxDegreeOfParallelism = degree },
            index =>
            {
                var sourcePage = sourcePages[index];
                var title = planTitle ?? (sourcePages.Count == 1
                    ? stem
                    : stem + "_p" + sourcePage.Number.ToString("000", CultureInfo.InvariantCulture));
                var started = DateTime.Now;
                onPage?.Invoke(title + " start " + started.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture));
                var resultPath = Path.GetTempFileName();
                try
                {
                    string tiffPath;
                    lock (TiffNames)
                    {
                        tiffPath = TiffPath(pagesDirectory, FileNameSanitizer.Sanitize(title));
                        createdTiffs.Add(tiffPath);
                        // The file exists before the lock drops so the next page cannot take this name.
                        File.WriteAllBytes(tiffPath, Array.Empty<byte>());
                    }

                    rows[index] = RunRaster(
                        executable,
                        jobPath,
                        sourcePath,
                        sourcePage,
                        title,
                        tiffPath,
                        resultPath);
                }
                finally
                {
                    DeleteCreated(new List<string> { resultPath });
                    var ended = DateTime.Now;
                    onPage?.Invoke(title + " end " + ended.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture));
                }
            });

        return new List<PageRow>(rows);
    }

    private static int ParallelCap(IReadOnlyList<SourcePage> sourcePages)
    {
        long largest = 0;
        foreach (var sourcePage in sourcePages)
        {
            var width = (long)DevicePixels(sourcePage.WidthPoints);
            var height = (long)DevicePixels(sourcePage.HeightPoints);
            var bytes = width * height * RasterBytesPerPixel;
            if (bytes > largest)
                largest = bytes;
        }

        var byMemory = largest > 0 ? ParallelByteBudget / largest : 1L;
        var byProcessor = (long)Environment.ProcessorCount - 1;
        var cap = byProcessor;
        if (byMemory < cap)
            cap = byMemory;
        if (ParallelWorkerLimit < cap)
            cap = ParallelWorkerLimit;
        if (cap < 1)
            cap = 1;

        return (int)cap;
    }

    public static bool IsRasterArgument(IReadOnlyList<string> args)
    {
        return args.Count > 0 && string.Equals(args[0], RasterArgument, StringComparison.Ordinal);
    }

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

        var executable = Path.Combine(directory, "Workbench.Editor.exe");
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
        if (args.Length != RasterArgCount || !IsRasterArgument(args))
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

    private static PageRow RunRaster(
        string executable,
        string jobPath,
        string sourcePath,
        SourcePage sourcePage,
        string title,
        string tiffPath,
        string resultPath)
    {
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (var argument in ArgumentsFor(new RasterRequest(jobPath, sourcePath, sourcePage, tiffPath, resultPath)))
            start.ArgumentList.Add(argument);

        using var process = Process.Start(start)
            ?? throw new InvalidOperationException("Raster process did not start.");
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            var detail = File.Exists(resultPath) ? File.ReadAllText(resultPath).Trim() : "";
            throw new InvalidOperationException(detail.Length == 0 ? "Raster process failed." : detail);
        }

        var photometric = File.Exists(resultPath) ? File.ReadAllText(resultPath).Trim() : "";
        return PageRowFor(jobPath, sourcePath, sourcePage, title, tiffPath, photometric);
    }
}
