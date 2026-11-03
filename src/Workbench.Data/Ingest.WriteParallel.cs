using System.Globalization;

namespace Workbench.Data;

public static partial class Ingest
{
    private const long ParallelByteBudget = (long)(1.5 * 1024 * 1024 * 1024);
    private const int ParallelWorkerLimit = 4;
    private const int RasterBytesPerPixel = 4;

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
                try
                {
                    rows[index] = WritePage(jobPath, pagesDirectory, sourcePath, sourcePage, title, createdTiffs);
                }
                finally
                {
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
}
