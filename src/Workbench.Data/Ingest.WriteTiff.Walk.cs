using System.Diagnostics;
using System.Globalization;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public static partial class Ingest
{
    internal static string? WriteTiff(
        string jobPath,
        IReadOnlyList<string> sources,
        List<string> createdTiffs,
        Action<string>? log)
    {
        var started = Stopwatch.GetTimestamp();
        List<PageRow>? stored = null;
        try
        {
            if (sources.Count == 0)
                return null;

            var missing = WriteStride(jobPath, sources, createdTiffs, RasterProgress, log, out var rows);
            if (missing is not null)
                return missing;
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

        return null;
    }

    private static void RemoveIngestedPages(string jobPath, List<PageRow>? stored)
    {
        if (stored is null)
            return;

        if (!JobStore.TryCanonical(jobPath, out var canonical))
            return;

        var database = Path.Combine(canonical, "project.sqlite");
        if (!File.Exists(database))
            return;

        using var connection = JobSqlite.Open(canonical, SqliteOpenMode.ReadWriteCreate);
        if (!JobSqlite.TableExists(connection, "Page"))
            return;

        for (var index = 0; index < stored.Count; index++)
        {
            connection.Execute(
                "DELETE FROM Page WHERE Id = @Id",
                new { Id = stored[index].Id });
        }
    }
}
