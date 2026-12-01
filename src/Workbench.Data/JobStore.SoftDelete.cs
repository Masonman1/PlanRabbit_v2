using System.Globalization;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class JobStore
{
    public string SoftDelete(string openFolder, string jobFolder, OpenJobHolder? handle, Action? releaseOpen)
    {
        if (string.IsNullOrWhiteSpace(jobFolder))
            throw new ArgumentException("Job folder leaf is missing.");

        var source = Path.GetFullPath(jobFolder);
        if (!CanOpen(source))
            throw new ArgumentException("Incomplete job folder is refused.");

        var store = Path.GetDirectoryName(source);
        if (string.IsNullOrEmpty(store))
            throw new ArgumentException("Job folder leaf is missing.");

        var leaf = Leaf(source);
        if (leaf.Length == 0)
            throw new ArgumentException("Job folder leaf is missing.");

        var bin = Path.Combine(store, "_deleted");
        Directory.CreateDirectory(bin);
        var target = DeletedTarget(bin, leaf);
        var deletingOpen = openFolder.Length > 0 && PathsEqual(source, openFolder);
        if (deletingOpen)
        {
            if (handle is null)
                throw new ArgumentNullException(nameof(handle));

            releaseOpen?.Invoke();
            Release(handle);
        }

        try
        {
            if (deletingOpen)
                SqliteConnection.ClearAllPools();

            MoveFolder(source, target);
        }
        catch
        {
            if (deletingOpen && handle is not null)
                Restore(handle, source);

            throw;
        }

        return target;
    }

    private static string DeletedTarget(string bin, string leaf)
    {
        var plain = Path.Combine(bin, leaf);
        if (!Taken(plain))
            return Path.GetFullPath(plain);

        var stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
        for (var extra = 0; extra < 100; extra++)
        {
            var name = extra == 0
                ? leaf + " " + stamp
                : leaf + " " + stamp + "-" + extra.ToString(CultureInfo.InvariantCulture);
            var path = Path.Combine(bin, name);
            if (!Taken(path))
                return Path.GetFullPath(path);
        }

        throw new IOException("Destination already has that folder.");
    }

    private static bool Taken(string path)
    {
        return Directory.Exists(path) || File.Exists(path);
    }
}
