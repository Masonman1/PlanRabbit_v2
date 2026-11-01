using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Workbench.Editor;

public sealed class FrameCache
{
    public const int Capacity = 3;

    private readonly LinkedList<Entry> _newestFirst = new();

    private readonly Dictionary<Key, LinkedListNode<Entry>> _nodes = new();

    public int Count => _nodes.Count;

    public void Clear()
    {
        _newestFirst.Clear();
        _nodes.Clear();
    }

    public static string? Place(string? pageId, string? tiffPath)
    {
        if (string.IsNullOrEmpty(pageId) || string.IsNullOrWhiteSpace(tiffPath))
            return null;

        var path = tiffPath.Trim();
        try
        {
            if (Path.IsPathRooted(path))
                path = Path.GetFullPath(path);
        }
        catch (Exception error) when (error is ArgumentException
            or NotSupportedException
            or PathTooLongException
            or IOException)
        {
            return null;
        }

        return pageId + "\n" + path;
    }

    private static bool TryKey(string? pageId, string? tiffPath, out Key key)
    {
        key = default;
        var place = Place(pageId, tiffPath);
        if (place is null || string.IsNullOrEmpty(pageId))
            return false;

        var path = place[(pageId.Length + 1)..];
        key = new Key(pageId, path);
        return true;
    }

    public BitmapSource? Open(string pageId, string tiffPath)
    {
        if (!TryKey(pageId, tiffPath, out var key))
            return null;

        if (_nodes.TryGetValue(key, out var existing))
        {
            Touch(existing);
            return existing.Value.Bitmap;
        }

        var bitmap = Decode(key.TiffPath);
        if (bitmap is null)
            return null;

        while (_nodes.Count >= Capacity)
            DropOldest();

        var node = _newestFirst.AddFirst(new Entry(key, bitmap));
        _nodes.Add(key, node);
        return bitmap;
    }

    private void Touch(LinkedListNode<Entry> node)
    {
        _newestFirst.Remove(node);
        _newestFirst.AddFirst(node);
    }

    private void DropOldest()
    {
        var oldest = _newestFirst.Last;
        if (oldest is null)
            return;

        _newestFirst.RemoveLast();
        _nodes.Remove(oldest.Value.Key);
    }

    private static BitmapSource? Decode(string path)
    {
        if (!File.Exists(path))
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

    private readonly record struct Key(string PageId, string TiffPath);

    private sealed record Entry(Key Key, BitmapSource Bitmap);
}
