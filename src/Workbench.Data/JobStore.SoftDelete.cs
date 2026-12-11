using System.Globalization;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class JobStore
{
    public string SoftDelete(string openFolder, string jobFolder)
    {
        if (!TryCanonical(jobFolder, out var source))
            throw new IOException("Job folder was not moved.");

        var store = Path.GetDirectoryName(source) ?? "";
        var leaf = Leaf(source);
        var bin = Path.Combine(store, "_deleted");
        Directory.CreateDirectory(bin);
        var target = DeletedTarget(bin, leaf);
        if (openFolder.Length > 0 && PathsEqual(source, openFolder))
            SqliteConnection.ClearAllPools();

        MoveFolder(source, target);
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
