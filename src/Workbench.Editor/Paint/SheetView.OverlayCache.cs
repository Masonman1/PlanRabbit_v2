using System.Windows.Media;
using System.Windows.Media.Imaging;
using Workbench.Data;

namespace Workbench.Editor;

public partial class SheetView
{
    private static readonly Dictionary<string, BitmapSource> _overlayDecoded = new(StringComparer.Ordinal);

    private static readonly Dictionary<string, BitmapSource> _overlayResident = new(StringComparer.Ordinal);

    private static bool TryResidentOverlay(PageOverlayRow row, Color color, out BitmapSource? bitmap)
    {
        var residentKey = OverlayResidentKey(row);
        if (_overlayResident.TryGetValue(residentKey, out var stored))
        {
            bitmap = stored;
            return true;
        }

        bitmap = null;
        if (!TrySourceOverlay(row, out var source) || source is null)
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

    private static bool TrySourceOverlay(PageOverlayRow row, out BitmapSource? source)
    {
        var sourceKey = OverlaySourceKey(row);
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

            source = MainWindow.DecodeSheetFrame(row.SourcePath);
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

    internal static void PopulateOverlayCaches()
    {
        IReadOnlyList<PageOverlayRow> rows;
        try
        {
            rows = new PageOverlay().Listed();
        }
        catch (Exception)
        {
            return;
        }

        foreach (var row in rows)
        {
            if (row.Id.Length == 0 || row.SourcePath.Length == 0 || !TryOverlayColor(row.Color, out var color))
                continue;

            TryResidentOverlay(row, color, out _);
        }
    }

    private static string OverlaySourceKey(PageOverlayRow row)
    {
        return JobStore.OpenFolder + "\n" + row.SourcePageId + "\n" + row.SourcePath;
    }

    private static string OverlayResidentKey(PageOverlayRow row)
    {
        return OverlaySourceKey(row) + "\n" + row.Color;
    }
}
