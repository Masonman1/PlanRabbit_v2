using System.Globalization;
using System.Windows.Media;

namespace Workbench.Editor;

internal interface IPropertyFlag
{
    bool RowLocked { get; }

    bool RowLit { get; }
}

public static class PropertyColumns
{
    private static readonly SolidColorBrush DeveloperLock = Freeze(0xD6, 0xE3, 0xF0);

    private static readonly SolidColorBrush CustomLock = Freeze(0xF8, 0xE8, 0xC0);

    public static IReadOnlyList<string> Units { get; } =
    [
        "IN",
        "FT",
        "YD",
        "MI",
        "MM",
        "CM",
        "M",
        "KM",
        "$",
        "Scale Units"
    ];

    internal static bool TryEditUnit(string column, string text, out UnitEdit edit)
    {
        edit = default;
        if (!Listed(text))
            return false;

        if (column == "InputUnits")
        {
            edit = new UnitEdit
            {
                Input = text,
                Output = text,
                WroteOutput = true
            };
            return true;
        }

        if (column == "OutputUnits")
        {
            edit = new UnitEdit
            {
                Output = text
            };
            return true;
        }

        return false;
    }

    internal static bool CanEdit(string column, bool locked, bool primitive)
    {
        if (column == "OnForm")
            return true;

        if (primitive || column == "Result")
            return false;

        if (locked && column != "Lock")
            return false;

        switch (column)
        {
            case "Name":
            case "Formula":
            case "InputUnits":
            case "OutputUnits":
            case "Lock":
            case "Lightbulb":
            case "AdvancedGroup":
            case "Group":
                return true;
            default:
                return false;
        }
    }

    internal static bool IsLocked(object? row)
    {
        return row is IPropertyFlag flag && flag.RowLocked;
    }

    internal static bool IsLit(object? row)
    {
        return row is IPropertyFlag flag && flag.RowLit;
    }

    internal static Brush? LockBrush(bool custom, object? row)
    {
        if (!IsLocked(row))
            return null;

        return LockColor(custom);
    }

    internal static Brush LockColor(bool custom)
    {
        return custom ? CustomLock : DeveloperLock;
    }

    internal static bool StaysHidden(string? name)
    {
        return string.Equals(name, "AdvancedGroup", StringComparison.Ordinal);
    }

    internal static bool Lit(string? lightbulb)
    {
        return int.TryParse(lightbulb, NumberStyles.Integer, CultureInfo.InvariantCulture, out var input)
            && input != 0;
    }

    private static bool Listed(string text)
    {
        foreach (var unit in Units)
        {
            if (string.Equals(unit, text, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static SolidColorBrush Freeze(byte red, byte green, byte blue)
    {
        var brush = new SolidColorBrush(Color.FromRgb(red, green, blue));
        brush.Freeze();
        return brush;
    }

    internal readonly struct UnitEdit
    {
        internal string Input { get; init; }

        internal string Output { get; init; }

        internal bool WroteOutput { get; init; }
    }
}
