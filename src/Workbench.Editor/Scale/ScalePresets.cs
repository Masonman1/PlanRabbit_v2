using System.Globalization;
using System.Text.RegularExpressions;

namespace Workbench.Editor;

public readonly record struct ScalePreset(string Family, string Label, double FeetPerPaperInch)
{
    public string Caption => string.IsNullOrEmpty(Family) ? Label : Family + " " + Label;
}

public static class ScalePresets
{
    private static readonly Regex MixedFeet = new(
        @"^(?:(?<whole>\d+)\s*[-\s]\s*)?(?<num>\d+)\s*/\s*(?<den>\d+)$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex DigitFeet = new(
        @"^(?:\d+\.\d+|\d+|\.\d+)$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    // Feet per paper inch. An architectural paper-inch fraction stands for one foot.
    public static IReadOnlyList<ScalePreset> Architectural { get; } = new ScalePreset[]
    {
        Preset("Architectural", "3\" = 1' 0\"", 1d / 3d),
        Preset("Architectural", "1 1/2\" = 1' 0\"", 2d / 3d),
        Preset("Architectural", "1\" = 1' 0\"", 1d),
        Preset("Architectural", "3/4\" = 1' 0\"", 4d / 3d),
        Preset("Architectural", "1/2\" = 1' 0\"", 2d),
        Preset("Architectural", "3/8\" = 1' 0\"", 8d / 3d),
        Preset("Architectural", "1/4\" = 1' 0\"", 4d),
        Preset("Architectural", "3/16\" = 1' 0\"", 16d / 3d),
        Preset("Architectural", "1/8\" = 1' 0\"", 8d),
        Preset("Architectural", "3/32\" = 1' 0\"", 32d / 3d),
        Preset("Architectural", "1/16\" = 1' 0\"", 16d),
        Preset("Architectural", "1/32\" = 1' 0\"", 32d)
    };

    public static IReadOnlyList<ScalePreset> Engineer { get; } = new ScalePreset[]
    {
        Preset("Engineer", "1\" = 10'", 10d),
        Preset("Engineer", "1\" = 20'", 20d),
        Preset("Engineer", "1\" = 30'", 30d),
        Preset("Engineer", "1\" = 40'", 40d),
        Preset("Engineer", "1\" = 50'", 50d),
        Preset("Engineer", "1\" = 60'", 60d),
        Preset("Engineer", "1\" = 100'", 100d)
    };

    public static IReadOnlyList<ScalePreset> Ratio { get; } = new ScalePreset[]
    {
        Preset("Ratio", "1:1", 1d / 12d),
        Preset("Ratio", "1:2", 2d / 12d),
        Preset("Ratio", "1:5", 5d / 12d),
        Preset("Ratio", "1:10", 10d / 12d),
        Preset("Ratio", "1:20", 20d / 12d),
        Preset("Ratio", "1:50", 50d / 12d),
        Preset("Ratio", "1:100", 100d / 12d),
        Preset("Ratio", "1:200", 200d / 12d),
        Preset("Ratio", "1:500", 500d / 12d),
        Preset("Ratio", "1:1000", 1000d / 12d)
    };

    public static bool TryFeet(string? text, out double feet)
    {
        feet = 0;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var value = text.Trim();
        var mixed = MixedFeet.Match(value);
        if (mixed.Success)
        {
            if (!long.TryParse(mixed.Groups["den"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var den) || den <= 0)
                return false;

            if (!long.TryParse(mixed.Groups["num"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var num))
                return false;

            var whole = 0L;
            if (mixed.Groups["whole"].Success
                && !long.TryParse(mixed.Groups["whole"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out whole))
                return false;

            feet = whole + (num / (double)den);
        }
        else
        {
            if (!DigitFeet.IsMatch(value))
                return false;

            if (!double.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out feet))
                return false;
        }

        if (!double.IsFinite(feet) || feet <= 0)
        {
            feet = 0;
            return false;
        }

        return true;
    }

    private static ScalePreset Preset(string family, string label, double feetPerPaperInch)
    {
        return new ScalePreset(family, label, feetPerPaperInch);
    }
}

public partial class SheetView
{
    private readonly Dictionary<string, string> _scaleCaption = new();

    public string ScaleCaption(string? pageId)
    {
        if (pageId is not null && _scaleCaption.TryGetValue(pageId, out var caption))
            return caption;

        return "";
    }
}
