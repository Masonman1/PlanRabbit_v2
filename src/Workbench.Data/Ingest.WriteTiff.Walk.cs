using UglyToad.PdfPig;

namespace Workbench.Data;

public static partial class Ingest
{
    internal static void WriteTiff(
        string jobPath,
        IReadOnlyList<CopiedPlan> plans,
        List<string> createdTiffs,
        Action<string>? onPage)
    {
        var pagesDirectory = Path.Combine(jobPath, "pages");
        var pages = new List<ParallelPage>();
        foreach (var plan in plans)
        {
            var sourcePages = ReadPages(plan.FullPath);
            var stem = FileNameSanitizer.Sanitize(Path.GetFileNameWithoutExtension(plan.FullPath));
            foreach (var sourcePage in sourcePages)
            {
                pages.Add(new ParallelPage(
                    plan.RelativePath,
                    plan.Title,
                    stem,
                    sourcePages.Count,
                    sourcePage));
            }
        }

        if (pages.Count == 0)
            return;

        try
        {
            var rows = WriteParallel(
                jobPath,
                pagesDirectory,
                pages,
                createdTiffs,
                RasterProgress);
            if (rows.Count == 0)
                return;

            InsertPages(jobPath, rows);
        }
        catch
        {
            RemoveRawPalettes(createdTiffs);
            throw;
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
