using System.Globalization;
using System.Text;

namespace Workbench.Data;

public static class FileNameSanitizer
{
    public static string Sanitize(string name)
    {
        var buffer = new StringBuilder();
        var inRun = false;
        if (!string.IsNullOrEmpty(name))
        {
            foreach (var character in name)
            {
                if (character == ' ' || character < ' ' || IsDropped(character))
                {
                    inRun = true;
                    continue;
                }

                if (inRun && buffer.Length > 0)
                    buffer.Append(' ');

                inRun = false;
                buffer.Append(character);
            }
        }

        var end = buffer.Length;
        while (end > 0 && (buffer[end - 1] == ' ' || buffer[end - 1] == '.'))
            end--;

        var sanitized = end == 0 ? "" : buffer.ToString(0, end);
        if (sanitized.Length == 0)
            sanitized = "page";

        if (IsReserved(sanitized))
            sanitized += "_";

        return sanitized;
    }

    public static string FolderLeaf(int number, string name)
    {
        return number.ToString(CultureInfo.InvariantCulture) + " " + Sanitize(name);
    }

    private static bool IsDropped(char character)
    {
        return character is '<' or '>' or ':' or '"' or '/' or '\\' or '|' or '?' or '*';
    }

    private static bool IsReserved(string name)
    {
        return name.ToUpperInvariant() switch
        {
            "CON" or "PRN" or "AUX" or "NUL" or
            "COM1" or "COM2" or "COM3" or "COM4" or "COM5" or
            "COM6" or "COM7" or "COM8" or "COM9" or
            "LPT1" or "LPT2" or "LPT3" or "LPT4" or "LPT5" or
            "LPT6" or "LPT7" or "LPT8" or "LPT9" => true,
            _ => false
        };
    }
}
