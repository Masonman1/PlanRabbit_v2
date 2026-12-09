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
        Action<Action<PlannedSheet>> feedPlans,
        Action<string>? log)
    {
        var started = Stopwatch.GetTimestamp();
        var pagesDirectory = Path.Combine(jobPath, "pages");
        using var inbox = new RasterInbox(LookAheadBound);
        var producer = Task.Factory.StartNew(
            () =>
            {
                var producerStarted = Stopwatch.GetTimestamp();
                try
                {
                    var sheets = new List<PlannedSheet>();
                    feedPlans(sheets.Add);
                    ExtractAhead(
                        LookAheadSheets(sheets, log),
                        (plan, pageNumber, index) => ExtractOnePage(plan, pageNumber, index, log),
                        inbox);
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
        catch (Exception error)
        {
            inbox.Fail(error);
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

    private static List<LookAheadSheet> LookAheadSheets(IReadOnlyList<PlannedSheet> sheets, Action<string>? log)
    {
        var work = new List<LookAheadSheet>(sheets.Count);
        var nextIndex = 0;
        for (var sheet = 0; sheet < sheets.Count; sheet++)
        {
            var planned = sheets[sheet];
            if (planned.PageCount < 1)
                throw new InvalidDataException("PDF has no pages.");

            var firstIndex = nextIndex;
            var materialize = planned.Materialize;
            work.Add(new LookAheadSheet(
                () =>
                {
                    var started = Stopwatch.GetTimestamp();
                    try
                    {
                        return materialize();
                    }
                    finally
                    {
                        LogIngestTiming("producer-prepare", IngestPageTime(started, firstIndex), log);
                    }
                },
                planned.PageCount));
            nextIndex += planned.PageCount;
        }

        return work;
    }

    private static ParallelPage ExtractOnePage(CopiedPlan copied, int pageNumber, int index, Action<string>? log)
    {
        var openStarted = Stopwatch.GetTimestamp();
        using var document = PdfDocument.Open(copied.FullPath);
        LogIngestTiming("producer-open", IngestPageTime(openStarted, index), log);
        if (document.NumberOfPages < pageNumber)
            throw new InvalidDataException("PDF has no pages.");

        var pageStarted = Stopwatch.GetTimestamp();
        var extent = PageExtentFor(document, pageNumber);
        var stem = FileNameSanitizer.Sanitize(Path.GetFileNameWithoutExtension(copied.FullPath));
        var extracted = new ParallelPage(
            copied.RelativePath,
            copied.Title,
            stem,
            document.NumberOfPages,
            new SourcePage(pageNumber, extent.Width, extent.Height));
        LogIngestTiming("producer-page", IngestPageTime(pageStarted, index), log);
        return extracted;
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
