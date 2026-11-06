using System.Buffers.Binary;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Workbench.Editor;

public partial class MainWindow
{
    private const int PackBitsCompression = 32773;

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

    internal static BitmapSource? DecodeSheetFrame(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return null;

        try
        {
            bool packBits;
            BitmapSource? unpacked;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                packBits = TryUnpackPackBits(stream, out unpacked);
            }

            if (packBits)
                return unpacked;

            return DecodeLzwPage(path);
        }
        catch (Exception error) when (error is IOException
            or UnauthorizedAccessException
            or NotSupportedException
            or FileFormatException
            or ArgumentException
            or InvalidOperationException
            or OverflowException
            or OutOfMemoryException
            or COMException
            or IndexOutOfRangeException)
        {
            return null;
        }
    }

    private static bool TryUnpackPackBits(Stream stream, out BitmapSource? bitmap)
    {
        bitmap = null;
        if (!TryCompression(stream, out var compression))
            return false;

        if (compression != PackBitsCompression)
            return false;

        if (stream.Length < 8 || stream.Length > int.MaxValue)
            return true;

        var file = new byte[stream.Length];
        stream.Position = 0;
        stream.ReadExactly(file);
        bitmap = UnpackPackBitsPage(file);
        return true;
    }

    private static bool TryCompression(Stream stream, out int compression)
    {
        compression = 0;
        Span<byte> header = stackalloc byte[8];
        if (!TryRead(stream, header) || !TryEndian(header, out var little))
            return false;

        var offset = ReadU32(header, 4, little);
        if (offset < 8 || offset > stream.Length - 2)
            return false;

        stream.Position = offset;
        Span<byte> countBytes = stackalloc byte[2];
        if (!TryRead(stream, countBytes))
            return false;

        var count = ReadU16(countBytes, 0, little);
        if (count == 0 || count > 64)
            return false;

        var entries = new byte[count * 12];
        if (!TryRead(stream, entries))
            return false;

        for (var index = 0; index < count; index++)
        {
            var at = index * 12;
            if (ReadU16(entries, at, little) != 259)
                continue;

            return TryInline(entries.AsSpan(at, 12), little, out compression);
        }

        return false;
    }

    private static BitmapSource? UnpackPackBitsPage(byte[] file)
    {
        if (!TryEndian(file, out var little))
            return null;

        var offset = ReadU32(file, 4, little);
        if (offset < 8 || offset > file.Length - 2)
            return null;

        var count = ReadU16(file, (int)offset, little);
        var table = (int)offset + 2;
        if (count == 0 || count > 64 || table + (count * 12) + 4 > file.Length)
            return null;

        var width = 0;
        var height = 0;
        var samples = 1;
        var photometric = -1;
        var rowsPerStrip = 0;
        var planar = 1;
        var predictor = 1;
        var fillOrder = 1;
        var unit = 2;
        var dpiX = 0.0;
        var dpiY = 0.0;
        var tiled = false;
        uint[]? bits = null;
        uint[]? stripOffsets = null;
        uint[]? stripCounts = null;
        uint[]? colorMap = null;
        for (var index = 0; index < count; index++)
        {
            var at = table + (index * 12);
            var tag = ReadU16(file, at, little);
            switch (tag)
            {
                case 256:
                    if (!TryInline(file.AsSpan(at, 12), little, out width))
                        return null;
                    break;
                case 257:
                    if (!TryInline(file.AsSpan(at, 12), little, out height))
                        return null;
                    break;
                case 258:
                    if (!TryValues(file, at, little, out bits))
                        return null;
                    break;
                case 262:
                    if (!TryInline(file.AsSpan(at, 12), little, out photometric))
                        return null;
                    break;
                case 266:
                    if (!TryInline(file.AsSpan(at, 12), little, out fillOrder))
                        return null;
                    break;
                case 273:
                    if (!TryValues(file, at, little, out stripOffsets))
                        return null;
                    break;
                case 277:
                    if (!TryInline(file.AsSpan(at, 12), little, out samples))
                        return null;
                    break;
                case 278:
                    if (!TryInline(file.AsSpan(at, 12), little, out rowsPerStrip))
                        return null;
                    break;
                case 279:
                    if (!TryValues(file, at, little, out stripCounts))
                        return null;
                    break;
                case 282:
                    if (!TryRational(file, at, little, out dpiX))
                        return null;
                    break;
                case 283:
                    if (!TryRational(file, at, little, out dpiY))
                        return null;
                    break;
                case 284:
                    if (!TryInline(file.AsSpan(at, 12), little, out planar))
                        return null;
                    break;
                case 296:
                    if (!TryInline(file.AsSpan(at, 12), little, out unit))
                        return null;
                    break;
                case 317:
                    if (!TryInline(file.AsSpan(at, 12), little, out predictor))
                        return null;
                    break;
                case 320:
                    if (!TryValues(file, at, little, out colorMap))
                        return null;
                    break;
                case 322:
                case 323:
                    tiled = true;
                    break;
            }
        }

        var palette = photometric == 3 && samples == 1;
        var rgb = photometric == 2 && samples == 3;
        if (tiled || width <= 0 || height <= 0 || planar != 1 || predictor != 1 || fillOrder != 1)
            return null;

        if ((!palette && !rgb) || bits is null || bits.Length != samples)
            return null;

        for (var index = 0; index < bits.Length; index++)
        {
            if (bits[index] != 8)
                return null;
        }

        if (stripOffsets is null || stripCounts is null || stripOffsets.Length == 0 || stripOffsets.Length != stripCounts.Length)
            return null;

        if (palette && (colorMap is null || colorMap.Length != 768))
            return null;

        if (rowsPerStrip <= 0)
            rowsPerStrip = stripOffsets.Length == 1 ? height : 0;

        if (rowsPerStrip <= 0)
            return null;

        var rowBytes = checked(width * samples);
        var pixels = new byte[checked((long)rowBytes * height)];
        var row = 0;
        for (var strip = 0; strip < stripOffsets.Length; strip++)
        {
            var rows = rowsPerStrip;
            if (row + rows > height)
                rows = height - row;

            if (rows <= 0)
                return null;

            var expected = checked(rows * rowBytes);
            if (stripOffsets[strip] > int.MaxValue || stripCounts[strip] > int.MaxValue)
                return null;

            var start = (int)stripOffsets[strip];
            var length = (int)stripCounts[strip];
            if (start < 0 || length < 0 || (long)start + length > file.Length)
                return null;

            if (!UnpackPackBits(file.AsSpan(start, length), pixels.AsSpan(row * rowBytes, expected)))
                return null;

            row += rows;
        }

        if (row != height)
            return null;

        BitmapPalette? colors = null;
        PixelFormat format;
        if (palette)
        {
            format = PixelFormats.Indexed8;
            var tableColors = new Color[256];
            for (var index = 0; index < 256; index++)
            {
                tableColors[index] = Color.FromRgb(
                    (byte)(colorMap![index] >> 8),
                    (byte)(colorMap[256 + index] >> 8),
                    (byte)(colorMap[512 + index] >> 8));
            }

            colors = new BitmapPalette(tableColors);
        }
        else
        {
            format = PixelFormats.Rgb24;
        }

        var bitmap = BitmapSource.Create(
            width,
            height,
            PageDpi(dpiX, unit),
            PageDpi(dpiY, unit),
            format,
            colors,
            pixels,
            rowBytes);
        bitmap.Freeze();
        return bitmap;
    }

    private static bool UnpackPackBits(ReadOnlySpan<byte> source, Span<byte> dest)
    {
        var read = 0;
        var written = 0;
        while (written < dest.Length)
        {
            if ((uint)read >= (uint)source.Length)
                return false;

            var header = (sbyte)source[read++];
            if (header >= 0)
            {
                var literal = header + 1;
                if ((uint)read + (uint)literal > (uint)source.Length || (uint)written + (uint)literal > (uint)dest.Length)
                    return false;

                source.Slice(read, literal).CopyTo(dest.Slice(written, literal));
                read += literal;
                written += literal;
                continue;
            }

            if (header == -128)
                continue;

            var run = 1 - header;
            if ((uint)read >= (uint)source.Length || (uint)written + (uint)run > (uint)dest.Length)
                return false;

            dest.Slice(written, run).Fill(source[read]);
            read++;
            written += run;
        }

        return true;
    }

    private static double PageDpi(double perUnit, int unit)
    {
        if (perUnit <= 0 || !double.IsFinite(perUnit))
            return 96;

        if (unit == 3)
            perUnit *= 2.54;

        if (unit == 2 || unit == 3)
            return perUnit;

        return 96;
    }

    private static BitmapSource? DecodeLzwPage(string path)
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
        var pixels = new byte[checked(stride * (long)height)];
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

    private static bool TryEndian(ReadOnlySpan<byte> file, out bool little)
    {
        little = true;
        if (file.Length < 8)
            return false;

        if (file[0] == 0x49 && file[1] == 0x49)
            little = true;
        else if (file[0] == 0x4D && file[1] == 0x4D)
            little = false;
        else
            return false;

        return ReadU16(file, 2, little) == 42;
    }

    private static bool TryInline(ReadOnlySpan<byte> entry, bool little, out int value)
    {
        value = 0;
        if (entry.Length < 12)
            return false;

        var type = ReadU16(entry, 2, little);
        var count = ReadU32(entry, 4, little);
        if (count != 1)
            return false;

        if (type == 3)
        {
            value = ReadU16(entry, 8, little);
            return true;
        }

        if (type != 4)
            return false;

        var raw = ReadU32(entry, 8, little);
        if (raw > int.MaxValue)
            return false;

        value = (int)raw;
        return true;
    }

    private static bool TryValues(ReadOnlySpan<byte> file, int at, bool little, out uint[]? values)
    {
        values = null;
        if ((uint)at > file.Length - 12)
            return false;

        var type = ReadU16(file, at + 2, little);
        var count = ReadU32(file, at + 4, little);
        var size = type switch
        {
            1 => 1,
            3 => 2,
            4 => 4,
            _ => 0
        };
        if (size == 0 || count == 0 || count > 4096)
            return false;

        var bytes = (long)size * count;
        ReadOnlySpan<byte> raw;
        if (bytes <= 4)
        {
            raw = file.Slice(at + 8, (int)bytes);
        }
        else
        {
            var dataAt = ReadU32(file, at + 8, little);
            if (dataAt > file.Length || bytes > file.Length - dataAt)
                return false;

            raw = file.Slice((int)dataAt, (int)bytes);
        }

        var result = new uint[count];
        for (var index = 0; index < count; index++)
        {
            var position = index * size;
            result[index] = size switch
            {
                1 => raw[position],
                2 => ReadU16(raw, position, little),
                _ => ReadU32(raw, position, little)
            };
        }

        values = result;
        return true;
    }

    private static bool TryRational(ReadOnlySpan<byte> file, int at, bool little, out double value)
    {
        value = 0;
        if ((uint)at > file.Length - 12)
            return false;

        if (ReadU16(file, at + 2, little) != 5 || ReadU32(file, at + 4, little) != 1)
            return false;

        var dataAt = ReadU32(file, at + 8, little);
        if (dataAt > file.Length - 8)
            return false;

        var numerator = ReadU32(file, (int)dataAt, little);
        var denominator = ReadU32(file, (int)dataAt + 4, little);
        if (denominator == 0)
            return false;

        value = numerator / (double)denominator;
        return double.IsFinite(value);
    }

    private static bool TryRead(Stream stream, Span<byte> buffer)
    {
        var read = 0;
        while (read < buffer.Length)
        {
            var count = stream.Read(buffer[read..]);
            if (count == 0)
                return false;

            read += count;
        }

        return true;
    }

    private static ushort ReadU16(ReadOnlySpan<byte> file, int offset, bool little)
    {
        var raw = file.Slice(offset, 2);
        return little
            ? BinaryPrimitives.ReadUInt16LittleEndian(raw)
            : BinaryPrimitives.ReadUInt16BigEndian(raw);
    }

    private static uint ReadU32(ReadOnlySpan<byte> file, int offset, bool little)
    {
        var raw = file.Slice(offset, 4);
        return little
            ? BinaryPrimitives.ReadUInt32LittleEndian(raw)
            : BinaryPrimitives.ReadUInt32BigEndian(raw);
    }
}
