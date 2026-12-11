namespace Workbench.Data;

public partial class JobStore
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

    public static bool IsHiddenCloud(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !TryCanonical(path, out var canonical))
            return false;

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

    public static bool PathsEqual(string left, string right)
    {
        if (!TryCanonical(left, out var leftPath) || !TryCanonical(right, out var rightPath))
            return false;

        return string.Equals(leftPath, rightPath, StringComparison.OrdinalIgnoreCase);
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

    public static bool IsUnder(string candidate, string root)
    {
        if (candidate.Equals(root, StringComparison.OrdinalIgnoreCase))
            return true;

        var prefix = root.EndsWith(Path.DirectorySeparatorChar)
            ? root
            : root + Path.DirectorySeparatorChar;
        return candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    public static bool TryCanonical(string? path, out string canonical)
    {
        canonical = "";
        if (string.IsNullOrWhiteSpace(path))
            return false;

        if (path.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
            return false;

        if (!DriveColonOnly(path))
            return false;

        if (path.Length >= 32767)
            return false;

        var full = Path.GetFullPath(path);
        var root = Path.GetPathRoot(full);
        if (!string.IsNullOrEmpty(root) && full.Equals(root, StringComparison.OrdinalIgnoreCase))
            canonical = full;
        else
            canonical = full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        return true;
    }

    private static bool DriveColonOnly(string path)
    {
        var colon = path.IndexOf(':');
        if (colon < 0)
            return true;

        if (colon != 1 || !char.IsAsciiLetter(path[0]))
            return false;

        return path.IndexOf(':', colon + 1) < 0;
    }
}
