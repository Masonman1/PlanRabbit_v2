namespace Workbench.Data;

public partial class AppCatalog
{
    private static readonly string[] LinearGroups = { "_Item", "_Takeoff Item", "_Line", "_Linear" };

    private static readonly string[] AreaGroups = { "_Item", "_Takeoff Item", "_Area" };

    private static readonly string[] CountGroups = { "_Item", "_Takeoff Item", "_Count" };

    private static readonly string[] SegmentGroups = { "_Item", "_Takeoff Item", "_Line", "_Segment" };

    private static readonly string[] AssemblyGroups = { "_Item", "_Assembly" };

    private static readonly string[] PartGroups = { "_Item", "_Part" };

    private static readonly string[] JobGroups = { "_Job" };

    private static readonly string[] ItemGroups = { "_Item" };

    public static IReadOnlyList<string> KnownGroups { get; } = CollectKnownGroups();

    internal const string GroupOrder =
        """
        CASE "Group"
            WHEN '_Item' THEN 0
            WHEN '_Takeoff Item' THEN 1
            WHEN '_Line' THEN 2
            WHEN '_Linear' THEN 3
            WHEN '_Area' THEN 4
            WHEN '_Count' THEN 5
            WHEN '_Assembly' THEN 6
            WHEN '_Part' THEN 7
            WHEN '_Job' THEN 8
            ELSE 9 END,
            OrderIndex,
            Name
        """;

    public static string CanonicalType(string? type)
    {
        if (string.IsNullOrWhiteSpace(type))
            return "";

        var name = type.Trim();
        if (string.Equals(name, "Linear", StringComparison.OrdinalIgnoreCase))
            return "Linear";

        if (string.Equals(name, "Area", StringComparison.OrdinalIgnoreCase))
            return "Area";

        if (string.Equals(name, "Count", StringComparison.OrdinalIgnoreCase))
            return "Count";

        if (string.Equals(name, "Segment", StringComparison.OrdinalIgnoreCase))
            return "Segment";

        if (string.Equals(name, "Assembly", StringComparison.OrdinalIgnoreCase))
            return "Assembly";

        if (string.Equals(name, "Part", StringComparison.OrdinalIgnoreCase))
            return "Part";

        if (string.Equals(name, "Job", StringComparison.OrdinalIgnoreCase))
            return "Job";

        if (string.Equals(name, "Item", StringComparison.OrdinalIgnoreCase))
            return "Item";

        return "";
    }

    public static IReadOnlyList<string> GroupsForType(string? type)
    {
        switch (CanonicalType(type))
        {
            case "Linear":
                return LinearGroups;
            case "Area":
                return AreaGroups;
            case "Count":
                return CountGroups;
            case "Segment":
                return SegmentGroups;
            case "Assembly":
                return AssemblyGroups;
            case "Part":
                return PartGroups;
            case "Job":
                return JobGroups;
            case "Item":
                return ItemGroups;
            default:
                return Array.Empty<string>();
        }
    }

    private static string[] CollectKnownGroups()
    {
        var groups = new List<string>();
        foreach (var set in new[]
        {
            LinearGroups,
            AreaGroups,
            CountGroups,
            SegmentGroups,
            AssemblyGroups,
            PartGroups,
            JobGroups,
            ItemGroups
        })
        {
            foreach (var name in set)
            {
                var known = false;
                foreach (var have in groups)
                {
                    if (string.Equals(have, name, StringComparison.Ordinal))
                    {
                        known = true;
                        break;
                    }
                }

                if (!known)
                    groups.Add(name);
            }
        }

        return groups.ToArray();
    }

    public static bool IsKnownGroup(string group)
    {
        foreach (var name in KnownGroups)
        {
            if (string.Equals(name, group, StringComparison.Ordinal))
                return true;
        }

        return false;
    }
}
