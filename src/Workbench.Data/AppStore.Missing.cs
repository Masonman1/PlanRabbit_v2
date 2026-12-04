using Dapper;
using Workbench.Domain;

namespace Workbench.Data;

public partial class AppStore
{
    public static bool FolderMissing(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return true;

        try
        {
            return !Directory.Exists(path);
        }
        catch (Exception error) when (error is ArgumentException or NotSupportedException or PathTooLongException or IOException or UnauthorizedAccessException)
        {
            return true;
        }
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

    public void RecreateDefault()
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
            throw new InvalidOperationException("Store is missing.");

        Directory.CreateDirectory(row.Path);
    }

    public void Relocate(string from, string to)
    {
        if (string.IsNullOrWhiteSpace(from))
            throw new ArgumentException("Path is not in the store list.");

        if (IsDefaultStore(from))
            throw new ArgumentException("That row cannot be relocated.");

        if (string.IsNullOrWhiteSpace(to) || !JobStore.TryCanonical(to, out var canonical))
            throw new ArgumentException("Path does not exist.");

        if (JobStore.IsHiddenCloud(canonical))
            throw new ArgumentException("Cloud-sync path is refused.");

        var match = Find(from);
        if (match.IsDefault == 1 || JobStore.PathsEqual(match.Path, DefaultPath()))
            throw new ArgumentException("That row cannot be relocated.");

        foreach (var row in List())
        {
            if (JobStore.PathsEqual(row.Path, canonical))
                throw new ArgumentException("Store is already registered.");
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
            WriteLastStore(canonical);
    }

    public void Remove(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("Path is not in the store list.");

        if (IsDefaultStore(path))
            throw new ArgumentException("That row cannot be removed.");

        var match = Find(path);
        if (match.IsDefault == 1 || JobStore.PathsEqual(match.Path, DefaultPath()))
            throw new ArgumentException("That row cannot be removed.");

        if (!FolderMissing(match.Path))
            throw new ArgumentException("Store folder is on disk.");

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
            WriteLastStore(DefaultPath());
    }

    private Store Find(string path)
    {
        foreach (var store in List())
        {
            if (!JobStore.PathsEqual(store.Path, path))
                continue;

            return store;
        }

        throw new ArgumentException("Path is not in the store list.");
    }

    private bool LastStoreMatches(string path)
    {
        string value;
        try
        {
            value = ReadLastStore();
        }
        catch (InvalidOperationException error) when (error.Message == "Preference is missing.")
        {
            return false;
        }

        return JobStore.PathsEqual(value, path);
    }
}
