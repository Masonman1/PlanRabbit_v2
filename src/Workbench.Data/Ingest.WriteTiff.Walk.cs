using UglyToad.PdfPig;

namespace Workbench.Data;

public static partial class Ingest
{
    internal static void WriteTiff(
        string jobPath,
        List<string> createdTiffs,
        Action<string>? onPage,
        Action<Action<CopiedPlan>> feedPlans)
    {
        var pagesDirectory = Path.Combine(jobPath, "pages");
        using var inbox = new RasterInbox();
        var producer = Task.Factory.StartNew(
            () =>
            {
                try
                {
                    feedPlans(plan => FeedPlan(plan, inbox));
                    inbox.Complete();
                }
                catch (Exception error)
                {
                    inbox.Fail(error);
                }
            },
            CancellationToken.None,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default);

        List<PageRow>? stored = null;
        try
        {
            var rows = WriteParallel(
                jobPath,
                pagesDirectory,
                inbox,
                createdTiffs,
                RasterProgress);
            if (rows.Count == 0)
                return;

            InsertPages(jobPath, rows);
            stored = rows;
            onPage?.Invoke("writing palette sidecars");
            WriteRawPalettes(createdTiffs);
        }
        catch
        {
            RemoveRawPalettes(createdTiffs);
            if (stored is not null)
            {
                for (var index = 0; index < stored.Count; index++)
                    RemoveBlankPage(jobPath, stored[index].Id);
            }

            throw;
        }
        finally
        {
            producer.GetAwaiter().GetResult();
        }
    }

    private static void FeedPlan(CopiedPlan plan, RasterInbox inbox)
    {
        var sourcePages = ReadPages(plan.FullPath);
        var stem = FileNameSanitizer.Sanitize(Path.GetFileNameWithoutExtension(plan.FullPath));
        for (var index = 0; index < sourcePages.Count; index++)
        {
            inbox.Add(new ParallelPage(
                plan.RelativePath,
                plan.Title,
                stem,
                sourcePages.Count,
                sourcePages[index]));
        }
    }

    private static void WriteRawPalettes(IReadOnlyList<string> tiffPaths)
    {
        var cap = Environment.ProcessorCount - 1;
        if (cap < 1)
            cap = 1;

        Parallel.ForEach(
            tiffPaths,
            new ParallelOptions { MaxDegreeOfParallelism = cap },
            WriteRawPalette);
        for (var index = 0; index < tiffPaths.Count; index++)
        {
            if (!File.Exists(RawPalettePath(tiffPaths[index])))
                throw new IOException("Palette sidecar was not written.");
        }
    }

    private static List<SourcePage> ReadPages(string pdfPath)
    {
        using var document = PdfDocument.Open(pdfPath);
        if (document.NumberOfPages < 1)
            throw new InvalidDataException("PDF has no pages.");

        var pages = new List<SourcePage>(document.NumberOfPages);
        for (var number = 1; number <= document.NumberOfPages; number++)
        {
            var page = document.GetPage(number);
            pages.Add(new SourcePage(number, page.Width, page.Height));
        }

        return pages;
    }

    private readonly record struct SourcePage(int Number, double WidthPoints, double HeightPoints);
}
