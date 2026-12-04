using System.Diagnostics;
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
                RasterProgress,
                log);
            var untilSidecars = Stopwatch.StartNew();
            if (rows.Count == 0)
                return;

            InsertPages(jobPath, rows, log);
            stored = rows;
            onPage?.Invoke("writing palette sidecars");
            LogIngestTiming(
                "WriteParallel return to palette sidecars",
                untilSidecars.ElapsedMilliseconds,
                log);
            WriteRawPalettes(createdTiffs);
        }
        catch
        {
            RemoveRawPalettes(createdTiffs);
            RemoveIngestedPages(jobPath, stored);
            throw;
        }
        finally
        {
            producer.GetAwaiter().GetResult();
        }
    }

    private static void FeedPlan(CopiedPlan plan, RasterInbox inbox)
    {
        var stem = FileNameSanitizer.Sanitize(Path.GetFileNameWithoutExtension(plan.FullPath));
        using var document = PdfDocument.Open(plan.FullPath);
        if (document.NumberOfPages < 1)
            throw new InvalidDataException("PDF has no pages.");

        var pageCount = document.NumberOfPages;
        for (var number = 1; number <= pageCount; number++)
        {
            var page = document.GetPage(number);
            inbox.Add(new ParallelPage(
                plan.RelativePath,
                plan.Title,
                stem,
                pageCount,
                new SourcePage(number, page.Width, page.Height)));
        }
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
