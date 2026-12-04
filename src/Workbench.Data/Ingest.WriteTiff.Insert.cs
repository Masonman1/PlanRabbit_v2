using System.Diagnostics;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public static partial class Ingest
{
    private static void InsertPages(string jobPath, List<PageRow> rows, Action<string>? log)
    {
        var elapsed = Stopwatch.StartNew();
        try
        {
            using var connection = JobSqlite.Open(jobPath, SqliteOpenMode.ReadWriteCreate);
            using var transaction = connection.BeginTransaction();
            var sort = connection.ExecuteScalar<long>(
                "SELECT COALESCE(MAX(SortOrder), 0) FROM Page",
                transaction: transaction);
            foreach (var row in rows)
            {
                sort++;
                connection.Execute(
                    """
                    INSERT INTO Page (
                        Id, SortOrder, Title, FilePath, Dpi,
                        SourcePath, SourcePageIndex, PixelWidth, PixelHeight,
                        Photometric, Rotation, WidthInches, HeightInches, LevelDegrees)
                    VALUES (
                        @Id, @SortOrder, @Title, @FilePath, @Dpi,
                        @SourcePath, @SourcePageIndex, @PixelWidth, @PixelHeight,
                        @Photometric, @Rotation, @WidthInches, @HeightInches, @LevelDegrees)
                    """,
                    new
                    {
                        row.Id,
                        SortOrder = sort,
                        row.Title,
                        row.FilePath,
                        Dpi,
                        row.SourcePath,
                        row.SourcePageIndex,
                        row.PixelWidth,
                        row.PixelHeight,
                        row.Photometric,
                        Rotation = 0,
                        row.WidthInches,
                        row.HeightInches,
                        LevelDegrees = 0
                    },
                    transaction);
            }

            transaction.Commit();
        }
        catch
        {
            var sidecars = new string[rows.Count];
            for (var index = 0; index < rows.Count; index++)
                sidecars[index] = Path.Combine(jobPath, rows[index].FilePath);

            RemoveRawPalettes(sidecars);
            throw;
        }
        finally
        {
            LogIngestTiming("InsertPages", elapsed.ElapsedMilliseconds, log);
        }
    }

    private readonly record struct PageRow(
        string Id,
        string Title,
        string FilePath,
        string SourcePath,
        int SourcePageIndex,
        int PixelWidth,
        int PixelHeight,
        string Photometric,
        double WidthInches,
        double HeightInches);
}
