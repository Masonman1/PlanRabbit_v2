namespace Workbench.Data;

public static partial class Ingest
{
    public static void Import(string jobPath, IReadOnlyList<string> sources, Action<string>? log = null)
    {
        if (sources is null)
            throw new ArgumentNullException(nameof(sources));

        if (string.IsNullOrWhiteSpace(jobPath))
            throw new ArgumentException("Job path is blank.");

        jobPath = Path.GetFullPath(jobPath);
        if (!JobStore.CanOpen(jobPath))
            throw new ArgumentException("Incomplete job folder is refused.");

        var createdTiffs = new List<string>();
        try
        {
            WriteTiff(jobPath, sources, createdTiffs, log);
        }
        catch
        {
            DeleteCreated(createdTiffs);
            throw;
        }
    }

    private static string RelativeToJob(string jobPath, string fullPath)
    {
        return Path.GetRelativePath(jobPath, Path.GetFullPath(fullPath));
    }

    private static void DeleteCreated(List<string> paths)
    {
        for (var index = paths.Count - 1; index >= 0; index--)
        {
            try
            {
                if (File.Exists(paths[index]))
                    File.Delete(paths[index]);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
            }
        }
    }
}
