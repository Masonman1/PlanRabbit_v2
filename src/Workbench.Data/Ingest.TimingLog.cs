using System.Diagnostics;
using System.Globalization;

namespace Workbench.Data;

public static partial class Ingest
{
    private static void LogIngestTiming(string name, string detail, Action<string>? log)
    {
        var line = "ingest-timing " + name + " " + detail;
        Debug.WriteLine(line);
        log?.Invoke(line);
    }

    private static string IngestMilliseconds(long startedAt)
    {
        var milliseconds = (long)Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds;
        return milliseconds.ToString(CultureInfo.InvariantCulture) + " ms";
    }
}
