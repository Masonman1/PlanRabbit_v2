namespace Workbench.Data;

public static partial class Ingest
{
    public const int PaletteColors = 256;

    public static string RawPalettePath(string tiffPath)
    {
        return tiffPath + ".raw";
    }

    internal static void RemoveRawPalette(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
        }
    }

    public static void RemoveRawPalettes(IReadOnlyList<string> tiffPaths)
    {
        for (var index = 0; index < tiffPaths.Count; index++)
            RemoveRawPalette(RawPalettePath(tiffPaths[index]));
    }
}
