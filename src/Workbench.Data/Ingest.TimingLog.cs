using System.Diagnostics;
using System.Globalization;

namespace Workbench.Data;

public static partial class Ingest
{
    // Temporary measurement of the pause after the last page raster and before palette sidecars. Remove after the numbers are recorded.
    private static void LogIngestTiming(string name, long milliseconds, Action<string>? log)
    {
        var line = "ingest-timing "
            + name
            + " "
            + milliseconds.ToString(CultureInfo.InvariantCulture)
            + " ms";
        Debug.WriteLine(line);
        log?.Invoke(line);
    }
}
