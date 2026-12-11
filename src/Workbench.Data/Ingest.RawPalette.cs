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
        if (!JobStore.TryCanonical(path, out var full) || !File.Exists(full))
            return;

        File.Delete(full);
    }

    public static void RemoveRawPalettes(IReadOnlyList<string> tiffPaths)
    {
        for (var index = 0; index < tiffPaths.Count; index++)
            RemoveRawPalette(RawPalettePath(tiffPaths[index]));
    }
}
