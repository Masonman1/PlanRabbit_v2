using System.Diagnostics;
using System.Globalization;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public static partial class Ingest
{
    internal static void WriteTiff(
        string jobPath,
        List<string> createdTiffs,
        Action<Action<PlannedSheet>> feedPlans,
        Action<string>? log)
    {
        var started = Stopwatch.GetTimestamp();
        var pagesDirectory = Path.Combine(jobPath, "pages");
        List<PageRow>? stored = null;
        try
        {
            List<ParallelPage> pages;
            var producerStarted = Stopwatch.GetTimestamp();
            try
            {
                var sheets = new List<PlannedSheet>();
                feedPlans(sheets.Add);
                pages = CollectPages(sheets, log);
            }
            finally
            {
                LogIngestTiming("producer", IngestMilliseconds(producerStarted), log);
            }

            if (pages.Count == 0)
                return;

            var rows = WriteStride(
                jobPath,
                pagesDirectory,
                pages,
                createdTiffs,
                RasterProgress,
                log);
            var insertStarted = Stopwatch.GetTimestamp();
            try
            {
                InsertPages(jobPath, rows);
                stored = rows;
            }
            finally
            {
                LogIngestTiming(
                    "insert-pages",
                    IngestMilliseconds(insertStarted)
                    + " count="
                    + rows.Count.ToString(CultureInfo.InvariantCulture),
                    log);
            }
        }
        catch
        {
            RemoveRawPalettes(createdTiffs);
            RemoveIngestedPages(jobPath, stored);
            throw;
        }
        finally
        {
            LogIngestTiming("wall", IngestMilliseconds(started), log);
        }
    }

    private static List<ParallelPage> CollectPages(IReadOnlyList<PlannedSheet> sheets, Action<string>? log)
    {
        var pages = new List<ParallelPage>();
        var nextIndex = 0;
        for (var sheet = 0; sheet < sheets.Count; sheet++)
        {
            var planned = sheets[sheet];
            if (planned.PageCount < 1)
                throw new InvalidDataException("PDF has no pages.");

            var firstIndex = nextIndex;
            var materialize = planned.Materialize;
            CopiedPlan copied;
            var prepareStarted = Stopwatch.GetTimestamp();
            try
            {
                copied = materialize();
            }
            finally
            {
                LogIngestTiming("producer-prepare", IngestPageTime(prepareStarted, firstIndex), log);
            }

            for (var number = 1; number <= planned.PageCount; number++)
            {
                pages.Add(ExtractOnePage(copied, number, nextIndex, log));
                nextIndex++;
            }
        }

        return pages;
    }

    private static ParallelPage ExtractOnePage(CopiedPlan copied, int pageNumber, int index, Action<string>? log)
    {
        var openStarted = Stopwatch.GetTimestamp();
        using var document = OpenPdfDocument(copied.FullPath);
        LogIngestTiming("producer-open", IngestPageTime(openStarted, index), log);
        if (document.NumberOfPages < pageNumber)
            throw new InvalidDataException("PDF has no pages.");

        var extent = PageExtentFor(document, pageNumber);
        var stem = FileNameSanitizer.Sanitize(Path.GetFileNameWithoutExtension(copied.FullPath));
        return new ParallelPage(
            copied.RelativePath,
            copied.Title,
            stem,
            document.NumberOfPages,
            new SourcePage(pageNumber, extent.Width, extent.Height));
    }

    private static void RemoveIngestedPages(string jobPath, List<PageRow>? stored)
    {
        if (stored is null)
            return;

        try
        {
            using var connection = JobSqlite.Open(jobPath, SqliteOpenMode.ReadWriteCreate);
            for (var index = 0; index < stored.Count; index++)
            {
                connection.Execute(
                    "DELETE FROM Page WHERE Id = @Id",
                    new { Id = stored[index].Id });
            }
        }
        catch (Exception error) when (error is SqliteException or IOException or UnauthorizedAccessException)
        {
        }
    }

    private readonly record struct SourcePage(int Number, double WidthPoints, double HeightPoints);
}
