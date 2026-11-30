using System.Windows.Media;
using System.Windows.Media.Imaging;
using Workbench.Data;

namespace Workbench.Editor;

public partial class SheetView
{
    private static readonly Dictionary<string, BitmapSource> _overlayDecoded = new(StringComparer.Ordinal);

    private static readonly Dictionary<string, BitmapSource> _overlayResident = new(StringComparer.Ordinal);

    private static bool TryResidentOverlay(string folder, PageOverlayRow row, Color color, out BitmapSource? bitmap)
    {
        var residentKey = OverlayResidentKey(folder, row);
        if (_overlayResident.TryGetValue(residentKey, out var stored))
        {
            bitmap = stored;
            return true;
        }

        bitmap = null;
        if (!TrySourceOverlay(folder, row, out var source) || source is null)
            return false;

        try
        {
            bitmap = TintOverlay(source, color);
        }
        catch (Exception)
        {
            return false;
        }

        if (bitmap is null)
            return false;

        _overlayResident[residentKey] = bitmap;
        return true;
    }

    private static bool TrySourceOverlay(string folder, PageOverlayRow row, out BitmapSource? source)
    {
        var sourceKey = OverlaySourceKey(folder, row);
        if (_overlayDecoded.TryGetValue(sourceKey, out var stored))
        {
            source = stored;
            return true;
        }

        source = null;
        try
        {
            if (row.SourcePageId.Length == 0)
                return false;

            source = MainWindow.DecodeSheetFrame(folder, row.SourcePath);
        }
        catch (Exception)
        {
            return false;
        }

        if (source is null)
            return false;

        _overlayDecoded[sourceKey] = source;
        return true;
    }

    internal static void ClearOverlayCaches()
    {
        _overlayDecoded.Clear();
        _overlayResident.Clear();
    }

    internal static void PopulateOverlayCaches(string folder)
    {
        var rows = new PageOverlay().ListedFor(folder);

        foreach (var row in rows)
        {
            if (row.Id.Length == 0 || row.SourcePath.Length == 0 || !TryOverlayColor(row.Color, out var color))
                continue;

            TryResidentOverlay(folder, row, color, out _);
        }
    }

    private static string OverlaySourceKey(string folder, PageOverlayRow row)
    {
        return folder + "\n" + row.SourcePageId + "\n" + row.SourcePath;
    }

    private static string OverlayResidentKey(string folder, PageOverlayRow row)
    {
        return OverlaySourceKey(folder, row) + "\n" + row.Color;
    }
}
