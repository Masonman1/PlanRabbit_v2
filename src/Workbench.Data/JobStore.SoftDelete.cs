using System.Globalization;
using Microsoft.Data.Sqlite;

namespace Workbench.Data;

public partial class JobStore
{
    public string? SoftDelete(string openFolder, string jobFolder)
    {
        if (!TryCanonical(jobFolder, out var source))
            throw new IOException("Job folder was not moved.");

        var store = Path.GetDirectoryName(source) ?? "";
        var leaf = Leaf(source);
        var bin = Path.Combine(store, "_deleted");
        Directory.CreateDirectory(bin);
        var refused = DeletedTarget(bin, leaf, out var target);
        if (refused is not null)
            return refused;

        if (openFolder.Length > 0 && PathsEqual(source, openFolder))
            SqliteConnection.ClearAllPools();

        MoveFolder(source, target);
        return null;
    }

    private static string? DeletedTarget(string bin, string leaf, out string target)
    {
        var plain = Path.Combine(bin, leaf);
        if (!Taken(plain))
        {
            target = Path.GetFullPath(plain);
            return null;
        }

        var stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
        for (var extra = 0; extra < 100; extra++)
        {
            var name = extra == 0
                ? leaf + " " + stamp
                : leaf + " " + stamp + "-" + extra.ToString(CultureInfo.InvariantCulture);
            var path = Path.Combine(bin, name);
            if (!Taken(path))
            {
                target = Path.GetFullPath(path);
                return null;
            }
        }

        target = "";
        return "Destination already has that folder.";
    }

    private static bool Taken(string path)
    {
        return Directory.Exists(path) || File.Exists(path);
    }
}
