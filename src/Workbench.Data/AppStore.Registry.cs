using Dapper;
using Workbench.Domain;

namespace Workbench.Data;

public partial class AppStore
{
    private static readonly string[] CloudSegmentNames =
    {
        "Dropbox",
        "iCloudDrive",
        "iCloud",
        "Google Drive",
        "Creative Cloud Files",
        "Box Sync",
        "Box",
        "pCloud Drive",
        "MEGA"
    };

    private readonly AppCatalog _catalog;

    public AppStore(AppCatalog catalog)
    {
        _catalog = catalog;
    }

    public AppStore()
        : this(new AppCatalog())
    {
    }

    public static string DocumentsPath()
    {
        return Canonical(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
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
        if (string.IsNullOrWhiteSpace(path) || !TryCanonical(path, out var canonical) || !Directory.Exists(canonical))
            throw new ArgumentException("Path does not exist.");

        using var connection = _catalog.Open();
        var rows = connection.Query<Store>(
            "SELECT Path, IsDefault, SortOrder FROM Store").ToList();
        if (rows.Any(row => SamePath(row.Path, canonical)))
            throw new ArgumentException("Store is already registered.");

        if (IsCloudSync(canonical))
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
        if (SamePath(path, DocumentsPath()))
            throw new ArgumentException("Documents store cannot be removed.");

        var rows = connection.Query<Store>(
            "SELECT Path, IsDefault, SortOrder FROM Store").ToList();
        var match = rows.FirstOrDefault(row => SamePath(row.Path, path));
        if (match is null)
            return;

        if (match.IsDefault != 0)
            throw new ArgumentException("Documents store cannot be removed.");

        connection.Execute(
            "DELETE FROM Store WHERE Path = @Path",
            new { Path = match.Path });
    }

    public string ReadLastStore()
    {
        var value = new AppPreference(_catalog).Read(AppPreference.LastStoreKey).Value;
        if (string.IsNullOrEmpty(value))
            return DocumentsPath();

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

    private static bool TryCanonical(string path, out string canonical)
    {
        try
        {
            canonical = Canonical(path);
            return true;
        }
        catch (Exception error) when (error is ArgumentException or NotSupportedException or PathTooLongException or IOException)
        {
            canonical = "";
            return false;
        }
    }

    private static bool IsCloudSync(string canonical)
    {
        if (IsUnderOneDriveEnvironment(canonical))
            return true;

        foreach (var segment in canonical.Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
            StringSplitOptions.RemoveEmptyEntries))
        {
            if (segment.StartsWith("OneDrive", StringComparison.OrdinalIgnoreCase))
                return true;

            foreach (var name in CloudSegmentNames)
            {
                if (segment.Equals(name, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }

        return false;
    }

    private static bool IsUnderOneDriveEnvironment(string canonical)
    {
        var variables = Environment.GetEnvironmentVariables();
        foreach (var key in variables.Keys)
        {
            if (key is not string name || !name.StartsWith("OneDrive", StringComparison.OrdinalIgnoreCase))
                continue;

            if (variables[key] is not string value || string.IsNullOrWhiteSpace(value))
                continue;

            if (!TryCanonical(value, out var root))
                continue;

            if (IsUnder(canonical, root))
                return true;
        }

        return false;
    }

    private static bool IsUnder(string candidate, string root)
    {
        if (candidate.Equals(root, StringComparison.OrdinalIgnoreCase))
            return true;

        var prefix = root.EndsWith(Path.DirectorySeparatorChar)
            ? root
            : root + Path.DirectorySeparatorChar;
        return candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }
}
