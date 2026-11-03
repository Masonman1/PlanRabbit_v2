using Dapper;
using Workbench.Domain;

namespace Workbench.Data;

public partial class AppStore
{
    private readonly AppCatalog _catalog;

    public AppStore(AppCatalog catalog)
    {
        _catalog = catalog;
    }

    public AppStore()
        : this(new AppCatalog())
    {
    }

    public static string DefaultPath()
    {
        return Canonical(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PlanRabbit",
            "Jobs"));
    }

    public IReadOnlyList<Store> List()
    {
        using var connection = _catalog.Open();
        return connection.Query<Store>(
            "SELECT Path, IsDefault, SortOrder FROM Store ORDER BY SortOrder, Path").ToList();
    }

    public void Add(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !JobStore.TryCanonical(path, out var canonical) || !Directory.Exists(canonical))
            throw new ArgumentException("Path does not exist.");

        using var connection = _catalog.Open();
        var rows = connection.Query<Store>(
            "SELECT Path, IsDefault, SortOrder FROM Store").ToList();
        if (rows.Any(row => SamePath(row.Path, canonical)))
            throw new ArgumentException("Store is already registered.");

        if (JobStore.IsHiddenCloud(canonical))
            throw new ArgumentException("Cloud-sync path is refused.");

        var sortOrder = rows.Count == 0 ? 0 : rows.Max(row => row.SortOrder) + 1;
        connection.Execute(
            """
            INSERT INTO Store (Path, IsDefault, SortOrder)
            VALUES (@Path, 0, @SortOrder)
            """,
            new { Path = canonical, SortOrder = sortOrder });
    }

    public void Remove(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return;

        using var connection = _catalog.Open();
        if (SamePath(path, DefaultPath()))
            throw new ArgumentException("Default store cannot be removed.");

        var rows = connection.Query<Store>(
            "SELECT Path, IsDefault, SortOrder FROM Store").ToList();
        var match = rows.FirstOrDefault(row => SamePath(row.Path, path));
        if (match is null)
            return;

        if (match.IsDefault != 0)
            throw new ArgumentException("Default store cannot be removed.");

        connection.Execute(
            "DELETE FROM Store WHERE Path = @Path",
            new { Path = match.Path });
    }

    public string ReadLastStore()
    {
        var value = new AppPreference(_catalog).Read(AppPreference.LastStoreKey).Value;
        if (string.IsNullOrEmpty(value))
            return DefaultPath();

        return value;
    }

    public void WriteLastStore(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("Path is not in the store list.");

        using var connection = _catalog.Open();
        var rows = connection.Query<Store>(
            "SELECT Path, IsDefault, SortOrder FROM Store").ToList();
        var match = rows.FirstOrDefault(row => SamePath(row.Path, path));
        if (match is null)
            throw new ArgumentException("Path is not in the store list.");

        new AppPreference(_catalog).Write(new Preference
        {
            Key = AppPreference.LastStoreKey,
            Value = match.Path
        });
    }

    internal static bool SamePath(string left, string right)
    {
        return string.Equals(Canonical(left), Canonical(right), StringComparison.OrdinalIgnoreCase);
    }

    private static string Canonical(string path)
    {
        var full = Path.GetFullPath(path);
        var root = Path.GetPathRoot(full);
        if (!string.IsNullOrEmpty(root) && full.Equals(root, StringComparison.OrdinalIgnoreCase))
            return full;

        return full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }
}
