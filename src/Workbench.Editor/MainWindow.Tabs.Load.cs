using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Workbench.Editor;

public partial class MainWindow
{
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

        if (tab.Frame is not null || tab.PageId.Length > 0)
            ReleaseSheetFrame(tab);

        tab.Frame = frame;
        tab.PageId = pageId;
        tab.Place = place;
        tab.Title.Text = SheetTabTitle(name);
        tab.View.ApplyTemplate();
        tab.View.ShowPageBitmap(frame);
        SheetHost?.UpdateLayout();
        tab.View.FitRaster();
        LastPage.SetShown(pageId);
        _pageTreePlace = place;
        StampSheetPlaces();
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

    private static BitmapSource? DecodeSheetFrame(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return null;

        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var decoder = new TiffBitmapDecoder(
                stream,
                BitmapCreateOptions.PreservePixelFormat | BitmapCreateOptions.IgnoreImageCache,
                BitmapCacheOption.OnLoad);
            if (decoder.Frames.Count == 0)
                return null;

            BitmapSource frame = decoder.Frames[0];
            if (frame.Format != PixelFormats.Bgra32)
            {
                var converted = new FormatConvertedBitmap();
                converted.BeginInit();
                converted.Source = frame;
                converted.DestinationFormat = PixelFormats.Bgra32;
                converted.EndInit();
                frame = converted;
            }

            var width = frame.PixelWidth;
            var height = frame.PixelHeight;
            if (width <= 0 || height <= 0)
                return null;

            var stride = checked(width * 4);
            var pixels = new byte[checked(stride * height)];
            frame.CopyPixels(pixels, stride, 0);
            var dpiX = frame.DpiX > 0 && double.IsFinite(frame.DpiX) ? frame.DpiX : 96;
            var dpiY = frame.DpiY > 0 && double.IsFinite(frame.DpiY) ? frame.DpiY : 96;
            var bitmap = BitmapSource.Create(
                width,
                height,
                dpiX,
                dpiY,
                PixelFormats.Bgra32,
                null,
                pixels,
                stride);
            bitmap.Freeze();
            return bitmap;
        }
        catch (Exception error) when (error is IOException
            or UnauthorizedAccessException
            or NotSupportedException
            or FileFormatException
            or ArgumentException
            or InvalidOperationException
            or OverflowException
            or OutOfMemoryException
            or COMException)
        {
            return null;
        }
    }
}
