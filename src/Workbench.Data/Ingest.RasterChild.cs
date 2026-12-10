using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace Workbench.Data;

public static partial class Ingest
{
    private readonly record struct SourcePage(int Number, double WidthPoints, double HeightPoints);

    private readonly record struct OwnedPage(
        int Index,
        string SourcePath,
        int PageNumber,
        string Title,
        double WidthPoints,
        double HeightPoints);

    public static int ExecuteRaster(string[] args)
    {
        using var output = new StreamWriter(
            Console.OpenStandardOutput(),
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false))
        {
            AutoFlush = true
        };

        try
        {
            RunStride(args, output);
            return 0;
        }
        catch (Exception error)
        {
            output.WriteLine("raster-fail\t" + OneLine(error.Message));
            return 1;
        }
    }

    private static void RunStride(string[] args, StreamWriter output)
    {
        var assignment = ReadAssignment(args);
        var pagesDirectory = Path.Combine(assignment.JobPath, "pages");
        var plan = PlanOwned(assignment);
        var owned = plan.Pages;
        void LogChild(string line) => output.WriteLine(line);
        output.WriteLine("raster-count\t" + plan.PageCount.ToString(CultureInfo.InvariantCulture));

        FileStream? pdf = null;
        var openPath = "";
        try
        {
            for (var index = 0; index < owned.Count; index++)
            {
                var page = owned[index];
                var tiffPath = ReserveTiffPath(pagesDirectory, page.Title);
                output.WriteLine("raster-file\t" + tiffPath);
                output.WriteLine(
                    "raster-start\t"
                    + page.Index.ToString(CultureInfo.InvariantCulture)
                    + "\t"
                    + page.Title);

                var openStarted = Stopwatch.GetTimestamp();
                var opened = OpenPdfStream(ref pdf, ref openPath, page.SourcePath);
                var requested = RequestPageImage(
                    opened,
                    new SourcePage(page.PageNumber, page.WidthPoints, page.HeightPoints),
                    page.Index,
                    openStarted,
                    LogChild);
                var pixelWidth = requested.Bitmap.Width;
                var pixelHeight = requested.Bitmap.Height;
                var written = WritePageTiff(requested.Bitmap, tiffPath, page.Index, LogChild);
                var resultStarted = Stopwatch.GetTimestamp();
                try
                {
                    if (!string.Equals(written.Photometric, "Palette", StringComparison.Ordinal))
                        throw new InvalidOperationException("Raster process returned no photometric.");
                }
                finally
                {
                    var resultMs = IngestElapsedMilliseconds(resultStarted);
                    LogIngestTiming(
                        "page-stages",
                        "open-page="
                        + requested.OpenMilliseconds.ToString(CultureInfo.InvariantCulture)
                        + " raster="
                        + requested.RasterMilliseconds.ToString(CultureInfo.InvariantCulture)
                        + " bitmap="
                        + written.BitmapMilliseconds.ToString(CultureInfo.InvariantCulture)
                        + " tiff="
                        + written.TiffMilliseconds.ToString(CultureInfo.InvariantCulture)
                        + " result="
                        + resultMs.ToString(CultureInfo.InvariantCulture)
                        + " page="
                        + page.Index.ToString(CultureInfo.InvariantCulture),
                        LogChild);
                }

                output.WriteLine(
                    string.Join(
                        "\t",
                        "raster-done",
                        page.Index.ToString(CultureInfo.InvariantCulture),
                        page.PageNumber.ToString(CultureInfo.InvariantCulture),
                        pixelWidth.ToString(CultureInfo.InvariantCulture),
                        pixelHeight.ToString(CultureInfo.InvariantCulture),
                        written.Photometric,
                        page.Title,
                        page.SourcePath,
                        tiffPath));
            }
        }
        finally
        {
            pdf?.Dispose();
        }
    }

    private readonly record struct Assignment(int Worker, int Degree, string JobPath, string[] Sources, string[] Stems);

    private readonly record struct OwnedPlan(int PageCount, List<OwnedPage> Pages);

    private static Assignment ReadAssignment(string[] args)
    {
        if (args.Length < 5 || ((args.Length - 3) & 1) != 0)
            throw new InvalidOperationException("Raster arguments are not valid.");

        var worker = int.Parse(args[0], NumberStyles.Integer, CultureInfo.InvariantCulture);
        var degree = int.Parse(args[1], NumberStyles.Integer, CultureInfo.InvariantCulture);
        var jobPath = args[2];
        if (worker < 0 || degree < 1 || worker >= degree || string.IsNullOrWhiteSpace(jobPath))
            throw new InvalidOperationException("Raster arguments are not valid.");

        var count = (args.Length - 3) / 2;
        var sources = new string[count];
        var stems = new string[count];
        for (var index = 0; index < count; index++)
        {
            sources[index] = args[3 + (index * 2)];
            stems[index] = args[4 + (index * 2)];
            if (sources[index].Length == 0 || stems[index].Length == 0 || !File.Exists(sources[index]))
                throw new InvalidOperationException("Raster arguments are not valid.");
        }

        return new Assignment(worker, degree, jobPath, sources, stems);
    }

    private static OwnedPlan PlanOwned(Assignment assignment)
    {
        var owned = new List<OwnedPage>();
        var total = 0;
        var useBookmarks = assignment.Sources.Length == 1;
        for (var source = 0; source < assignment.Sources.Length; source++)
        {
            using var document = OpenPdfDocument(assignment.Sources[source]);
            var named = NameSourcePages(document, useBookmarks);
            var sourceCount = document.NumberOfPages;
            for (var index = 0; index < named.Count; index++)
            {
                var item = named[index];
                var global = total;
                total++;
                if (global % assignment.Degree != assignment.Worker)
                    continue;

                var extent = PageExtentFor(document, item.PageNumber);
                var title = item.Title ?? (sourceCount == 1
                    ? assignment.Stems[source]
                    : assignment.Stems[source] + "_p" + item.PageNumber.ToString("000", CultureInfo.InvariantCulture));
                owned.Add(new OwnedPage(
                    global,
                    assignment.Sources[source],
                    item.PageNumber,
                    title,
                    extent.Width,
                    extent.Height));
            }
        }

        return new OwnedPlan(total, owned);
    }

    private static string OneLine(string message)
    {
        if (string.IsNullOrEmpty(message))
            return "Raster process failed.";

        return message.Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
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
}
