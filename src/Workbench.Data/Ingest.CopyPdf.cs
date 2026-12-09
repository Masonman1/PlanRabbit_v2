using System.Globalization;
using UglyToad.PdfPig;

namespace Workbench.Data;

public static partial class Ingest
{
    internal readonly record struct CopiedPlan(string RelativePath, string FullPath, string? Title = null);

    internal readonly record struct PlannedSheet(Func<CopiedPlan> Materialize, int PageCount);

    internal static void CopyPdf(
        string jobPath,
        IReadOnlyList<string> sources,
        List<string> createdPlans,
        Action<PlannedSheet> feed)
    {
        if (sources.Count == 1)
        {
            var plan = CopySource(jobPath, sources[0], createdPlans);
            if (!SplitBookmarks(jobPath, plan, createdPlans, feed))
                feed(new PlannedSheet(() => plan, CopiedPageCount(plan)));

            return;
        }

        for (var index = 0; index < sources.Count; index++)
        {
            var plan = CopySource(jobPath, sources[index], createdPlans);
            feed(new PlannedSheet(() => plan, CopiedPageCount(plan)));
        }
    }

    private static int CopiedPageCount(CopiedPlan plan)
    {
        using var document = PdfDocument.Open(plan.FullPath);
        if (document.NumberOfPages < 1)
            throw new InvalidDataException("PDF has no pages.");

        return document.NumberOfPages;
    }

    private static CopiedPlan CopySource(string jobPath, string source, List<string> createdPlans)
    {
        var plansDirectory = Path.Combine(jobPath, "plans");
        if (string.IsNullOrWhiteSpace(source))
            throw new ArgumentException("Source path is blank.");

        var sourceFull = Path.GetFullPath(source);
        if (!File.Exists(sourceFull))
            throw new FileNotFoundException("Source PDF was not found.", sourceFull);

        var fileName = Path.GetFileName(sourceFull);
        var chosen = Path.Combine(plansDirectory, fileName);
        if (!SamePath(sourceFull, chosen))
        {
            var suffix = 1;
            while (File.Exists(chosen))
            {
                if (SameLengthAndBytes(sourceFull, chosen))
                    break;

                suffix++;
                chosen = Path.Combine(plansDirectory, CollidingName(fileName, suffix));
            }

            if (!File.Exists(chosen))
            {
                createdPlans.Add(chosen);
                File.Copy(sourceFull, chosen, overwrite: false);
            }
        }

        return new CopiedPlan(RelativeToJob(jobPath, chosen), Path.GetFullPath(chosen));
    }

    private static string CollidingName(string fileName, int suffix)
    {
        return Path.GetFileNameWithoutExtension(fileName)
            + "_"
            + suffix.ToString(CultureInfo.InvariantCulture)
            + Path.GetExtension(fileName);
    }

    private static bool SamePath(string left, string right)
    {
        return string.Equals(Path.GetFullPath(left), Path.GetFullPath(right), StringComparison.OrdinalIgnoreCase);
    }

    private static bool SameLengthAndBytes(string source, string existing)
    {
        var sourceLength = new FileInfo(source).Length;
        var existingLength = new FileInfo(existing).Length;
        if (sourceLength != existingLength)
            return false;

        const int size = 128 * 1024;
        using var left = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read, size);
        using var right = new FileStream(existing, FileMode.Open, FileAccess.Read, FileShare.Read, size);
        var leftBuffer = new byte[size];
        var rightBuffer = new byte[size];
        while (true)
        {
            var leftCount = Read(left, leftBuffer);
            var rightCount = Read(right, rightBuffer);
            if (leftCount != rightCount)
                return false;

            if (leftCount == 0)
                return true;

            if (!leftBuffer.AsSpan(0, leftCount).SequenceEqual(rightBuffer.AsSpan(0, rightCount)))
                return false;
        }
    }

    private static int Read(Stream stream, byte[] buffer)
    {
        var filled = 0;
        while (filled < buffer.Length)
        {
            var count = stream.Read(buffer, filled, buffer.Length - filled);
            if (count == 0)
                return filled;

            filled += count;
        }

        return filled;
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
