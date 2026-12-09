using System.Diagnostics;
using System.Globalization;
using Dapper;
using Microsoft.Data.Sqlite;
using UglyToad.PdfPig;

namespace Workbench.Data;

public static partial class Ingest
{
    internal static void WriteTiff(
        string jobPath,
        List<string> createdTiffs,
        Action<string>? onPage,
        Action<Action<CopiedPlan>> feedPlans,
        Action<string>? log)
    {
        var started = Stopwatch.GetTimestamp();
        var pagesDirectory = Path.Combine(jobPath, "pages");
        using var inbox = new RasterInbox();
        var producer = Task.Factory.StartNew(
            () =>
            {
                var producerStarted = Stopwatch.GetTimestamp();
                try
                {
                    var produced = 0;
                    var prepareStarted = Stopwatch.GetTimestamp();
                    feedPlans(plan =>
                    {
                        LogIngestTiming("producer-prepare", IngestPageTime(prepareStarted, produced), log);
                        produced = FeedPlan(plan, inbox, log, produced);
                        prepareStarted = Stopwatch.GetTimestamp();
                    });
                    inbox.Complete();
                }
                catch (Exception error)
                {
                    inbox.Fail(error);
                }
                finally
                {
                    LogIngestTiming("producer", IngestMilliseconds(producerStarted), log);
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
                RasterProgress,
                log);
            if (rows.Count == 0)
                return;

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

            onPage?.Invoke("writing palette sidecars");
            var paletteStarted = Stopwatch.GetTimestamp();
            try
            {
                WriteRawPalettes(createdTiffs);
            }
            finally
            {
                LogIngestTiming(
                    "palette-sidecars",
                    IngestMilliseconds(paletteStarted)
                    + " count="
                    + createdTiffs.Count.ToString(CultureInfo.InvariantCulture),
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
            try
            {
                producer.GetAwaiter().GetResult();
            }
            finally
            {
                LogIngestTiming("wall", IngestMilliseconds(started), log);
            }
        }
    }

    private static int FeedPlan(CopiedPlan plan, RasterInbox inbox, Action<string>? log, int nextIndex)
    {
        var openStarted = Stopwatch.GetTimestamp();
        var stem = FileNameSanitizer.Sanitize(Path.GetFileNameWithoutExtension(plan.FullPath));
        using var document = PdfDocument.Open(plan.FullPath);
        LogIngestTiming("producer-open", IngestPageTime(openStarted, nextIndex), log);
        if (document.NumberOfPages < 1)
            throw new InvalidDataException("PDF has no pages.");

        var pageCount = document.NumberOfPages;
        for (var number = 1; number <= pageCount; number++)
        {
            var pageStarted = Stopwatch.GetTimestamp();
            var page = document.GetPage(number);
            var index = nextIndex;
            nextIndex++;
            inbox.Add(new ParallelPage(
                plan.RelativePath,
                plan.Title,
                stem,
                pageCount,
                new SourcePage(number, page.Width, page.Height)));
            LogIngestTiming("producer-page", IngestPageTime(pageStarted, index), log);
        }

        return nextIndex;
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

    private readonly record struct SourcePage(int Number, double WidthPoints, double HeightPoints);
}
