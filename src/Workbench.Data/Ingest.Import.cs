namespace Workbench.Data;

public static partial class Ingest
{
    public static void Import(string jobPath, IReadOnlyList<string> sources, Action<string>? onPage = null, Action<string>? log = null)
    {
        if (sources is null)
            throw new ArgumentNullException(nameof(sources));

        if (string.IsNullOrWhiteSpace(jobPath))
            throw new ArgumentException("Job path is blank.");

        jobPath = Path.GetFullPath(jobPath);
        if (!JobStore.CanOpen(jobPath))
            throw new ArgumentException("Incomplete job folder is refused.");

        var createdPlans = new List<string>();
        var createdTiffs = new List<string>();
        try
        {
            WriteTiff(
                jobPath,
                createdTiffs,
                onPage,
                feed => CopyPdf(jobPath, sources, createdPlans, feed),
                log);
        }
        catch
        {
            DeleteCreated(createdTiffs);
            DeleteCreated(createdPlans);
            throw;
        }
    }
}
