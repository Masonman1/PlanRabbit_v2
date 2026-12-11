using Dapper;
using Workbench.Domain;

namespace Workbench.Data;

public partial class AppStore
{
    public static bool FolderMissing(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return true;

        if (!JobStore.TryCanonical(path, out var canonical))
            return false;

        return !Directory.Exists(canonical);
    }

    public IReadOnlyList<Store> Missing()
    {
        var found = new List<Store>();
        foreach (var store in List())
        {
            if (FolderMissing(store.Path))
                found.Add(store);
        }

        return found;
    }

    public bool IsDefaultStore(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !JobStore.PathsEqual(path, DefaultPath()))
            return false;

        foreach (var store in List())
        {
            if (store.IsDefault == 1 && JobStore.PathsEqual(store.Path, DefaultPath()))
                return true;
        }

        return false;
    }

    public string? RecreateDefault()
    {
        Store? row = null;
        foreach (var store in List())
        {
            if (store.IsDefault != 1 || !JobStore.PathsEqual(store.Path, DefaultPath()))
                continue;

            row = store;
            break;
        }

        if (row is null || string.IsNullOrWhiteSpace(row.Path))
            return "Store is missing.";

        Directory.CreateDirectory(row.Path);
        return null;
    }

    public string? Relocate(string from, string to)
    {
        if (string.IsNullOrWhiteSpace(from))
            return "Path is not in the store list.";

        if (IsDefaultStore(from))
            return "That row cannot be relocated.";

        if (string.IsNullOrWhiteSpace(to) || !JobStore.TryCanonical(to, out var canonical))
            return "Path does not exist.";

        if (JobStore.IsHiddenCloud(canonical))
            return "Cloud-sync path is refused.";

        var match = Find(from);
        if (match is null)
            return "Path is not in the store list.";

        if (match.IsDefault == 1 || JobStore.PathsEqual(match.Path, DefaultPath()))
            return "That row cannot be relocated.";

        foreach (var row in List())
        {
            if (JobStore.PathsEqual(row.Path, canonical))
                return "Store is already registered.";
        }

        Directory.CreateDirectory(canonical);
        using var connection = _catalog.Open();
        var changed = connection.Execute(
            """
            UPDATE Store
            SET Path = @Path
            WHERE Path = @Old
            """,
            new { Path = canonical, Old = match.Path });
        if (changed != 1)
            throw new InvalidOperationException("Store was not stored.");

        if (LastStoreMatches(from))
            return WriteLastStore(canonical);

        return null;
    }

    public string? Remove(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return "Path is not in the store list.";

        if (IsDefaultStore(path))
            return "That row cannot be removed.";

        var match = Find(path);
        if (match is null)
            return "Path is not in the store list.";

        if (match.IsDefault == 1 || JobStore.PathsEqual(match.Path, DefaultPath()))
            return "That row cannot be removed.";

        if (!FolderMissing(match.Path))
            return "Store folder is on disk.";

        using var connection = _catalog.Open();
        var changed = connection.Execute(
            """
            DELETE FROM Store
            WHERE Path = @Path AND IsDefault = 0
            """,
            new { Path = match.Path });
        if (changed != 1)
            throw new InvalidOperationException("Store was not removed.");

        if (LastStoreMatches(path))
            return WriteLastStore(DefaultPath());

        return null;
    }

    private Store? Find(string path)
    {
        foreach (var store in List())
        {
            if (!JobStore.PathsEqual(store.Path, path))
                continue;

            return store;
        }

        return null;
    }

    private bool LastStoreMatches(string path)
    {
        var value = ReadLastStore();
        if (string.IsNullOrEmpty(value))
            return false;

        return JobStore.PathsEqual(value, path);
    }
}
