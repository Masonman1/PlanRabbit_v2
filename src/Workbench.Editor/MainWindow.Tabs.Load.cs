using System.IO;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Data.Sqlite;
using Workbench.Data;

namespace Workbench.Editor;

public partial class MainWindow
{
    private const int RawPaletteBytes = Ingest.PaletteColors * 3;

    private const double RawPaletteDpi = 200;

    private void ShowPageOnActiveTab(string pageId, string? name, string fullPath, string place)
    {
        EnsureSheetTabHook();
        var tab = SelectedSheetTab();
        if (tab is null)
        {
            tab = AddEmptyTab();
            LoadSheetFrame(tab, pageId, name, fullPath, place);
            return;
        }

        if (tab.Frame is not null && tab.Place == place)
            return;

        LoadSheetFrame(tab, pageId, name, fullPath, place);
    }

    private void LoadSheetFrame(SheetTab tab, string pageId, string? name, string fullPath, string place)
    {
        var frame = DecodeSheetFrame(fullPath);
        if (frame is null)
            return;

        tab.View.GeometryRecordCancel();
        tab.View.ClearGuidelines();
        tab.View.EndCalibrate();
        ClearNextFinish();

        if (tab.Frame is not null || tab.PageId.Length > 0)
            ReleaseSheetFrame(tab);

        tab.Frame = frame;
        tab.PageId = pageId;
        tab.Place = place;
        tab.Title.Text = SheetTabTitle(name);
        tab.View.ApplyTemplate();
        tab.View.ShowPageBitmap(frame);
        tab.View.ShowStoredSections(pageId);
        SheetHost?.UpdateLayout();
        tab.View.FitRaster();
        LastPage.SetShown(this, pageId);
        StampSheetPlaces();
        ReloadInstanceLists();
    }

    internal void RefreshInstanceLists()
    {
        ReloadInstanceLists();
    }

    private void ReleaseSheetFrame(SheetTab tab)
    {
        tab.Frame = null;
        tab.PageId = "";
        tab.Place = "";
        tab.View.DropPageFiles();
        StampSheet(tab.View);
    }

    internal static BitmapSource? DecodeSheetFrame(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return null;

        try
        {
            var sidecar = Ingest.RawPalettePath(path);
            if (!File.Exists(sidecar))
                return null;

            if (!TryPagePixels(path, out var width, out var height))
                return null;

            return ReadRawPalette(sidecar, width, height);
        }
        catch (Exception error) when (error is IOException
            or UnauthorizedAccessException
            or NotSupportedException
            or ArgumentException
            or InvalidOperationException
            or OverflowException
            or OutOfMemoryException
            or COMException
            or IndexOutOfRangeException
            or SqliteException)
        {
            return null;
        }
    }

    private static bool TryPagePixels(string tiffPath, out int width, out int height)
    {
        width = 0;
        height = 0;
        var folder = JobStore.FolderOf(OpenJob.HeldFolder());
        if (!JobStore.IsJobOpen(folder))
            return false;

        var full = Path.GetFullPath(tiffPath);
        foreach (var page in new PageStore().ListFor(folder))
        {
            var stored = JobStore.JobFileFor(folder, page.FilePath);
            if (stored.Length == 0)
                continue;

            if (!string.Equals(stored, full, StringComparison.OrdinalIgnoreCase))
                continue;

            if (page.PixelWidth <= 0 || page.PixelHeight <= 0)
                return false;

            width = page.PixelWidth;
            height = page.PixelHeight;
            return true;
        }

        return false;
    }

    private static BitmapSource? ReadRawPalette(string sidecar, int width, int height)
    {
        var count = checked(width * height);
        var expected = RawPaletteBytes + (long)count;
        using var stream = new FileStream(sidecar, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        if (stream.Length != expected)
            return null;

        var colors = new byte[RawPaletteBytes];
        var pixels = new byte[count];
        using (var map = MemoryMappedFile.CreateFromFile(
            stream,
            null,
            0,
            MemoryMappedFileAccess.Read,
            HandleInheritability.None,
            true))
        using (var view = map.CreateViewAccessor(0, expected, MemoryMappedFileAccess.Read))
        {
            if (view.ReadArray(0, colors, 0, colors.Length) != colors.Length)
                return null;

            if (view.ReadArray(colors.Length, pixels, 0, pixels.Length) != pixels.Length)
                return null;
        }

        var table = new Color[Ingest.PaletteColors];
        for (var index = 0; index < Ingest.PaletteColors; index++)
        {
            var at = index * 3;
            table[index] = Color.FromRgb(colors[at], colors[at + 1], colors[at + 2]);
        }

        var bitmap = BitmapSource.Create(
            width,
            height,
            RawPaletteDpi,
            RawPaletteDpi,
            PixelFormats.Indexed8,
            new BitmapPalette(table),
            pixels,
            width);
        bitmap.Freeze();
        return bitmap;
    }
}
