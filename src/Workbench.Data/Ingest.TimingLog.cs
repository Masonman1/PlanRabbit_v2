using System.Diagnostics;
using System.Globalization;

namespace Workbench.Data;

public static partial class Ingest
{
    private const string IngestTimingPrefix = "ingest-timing ";

    private static void LogIngestTiming(string name, string detail, Action<string>? log)
    {
        RelayIngestTiming(IngestTimingPrefix + name + " " + detail, log);
    }

    private static bool IsIngestTimingLine(string line)
    {
        return line.StartsWith(IngestTimingPrefix, StringComparison.Ordinal);
    }

    private static void RelayIngestTiming(string line, Action<string>? log)
    {
        Debug.WriteLine(line);
        log?.Invoke(line);
    }

    private static long IngestElapsedMilliseconds(long startedAt)
    {
        return (long)Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds;
    }

    private static string IngestMilliseconds(long startedAt)
    {
        return IngestElapsedMilliseconds(startedAt).ToString(CultureInfo.InvariantCulture) + " ms";
    }

    private static string FormatIngestPage(long milliseconds, int pageIndex)
    {
        return milliseconds.ToString(CultureInfo.InvariantCulture)
            + " ms page="
            + pageIndex.ToString(CultureInfo.InvariantCulture);
    }

    private static string IngestPageTime(long startedAt, int pageIndex)
    {
        return FormatIngestPage(IngestElapsedMilliseconds(startedAt), pageIndex);
    }
}
