namespace Workbench.Data;

public static partial class Ingest
{
    public static string? Import(string jobPath, IReadOnlyList<string> sources, Action<string>? log = null)
    {
        if (sources is null)
            throw new ArgumentNullException(nameof(sources));

        if (!JobStore.TryCanonical(jobPath, out jobPath))
            return "Path does not exist.";

        if (!JobStore.IsComplete(jobPath))
            return "Incomplete job folder is refused.";

        var createdTiffs = new List<string>();
        string? missing;
        try
        {
            missing = WriteTiff(jobPath, sources, createdTiffs, log);
        }
        catch
        {
            DeleteCreated(createdTiffs);
            throw;
        }

        return missing;
    }

    private static string RelativeToJob(string jobPath, string fullPath)
    {
        return Path.GetRelativePath(jobPath, Path.GetFullPath(fullPath));
    }

    private static void DeleteCreated(List<string> paths)
    {
        for (var index = paths.Count - 1; index >= 0; index--)
        {
            if (!JobStore.TryCanonical(paths[index], out var full) || !File.Exists(full))
                continue;

            File.Delete(full);
        }
    }
}
