using System.Buffers.Binary;

namespace Workbench.RasterBaseline;

static class PaletteSidecar
{
    private const int PaletteColors = 256;

    internal static void Write(string tiffPath)
    {
        var sidecar = tiffPath + ".raw";
        try
        {
            using var tiff = new FileStream(tiffPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            var page = ReadPalettePage(tiff);
            using var raw = new FileStream(sidecar, FileMode.Create, FileAccess.Write, FileShare.None);
            raw.Write(page.Palette);
            var pixels = (long)page.Width * page.Height;
            var expanded = PackBitsExpand.Unpack(page.Strip, raw.Write);
            if (expanded.Stop != PackBitsExpand.ExpandStop.Done)
                throw new InvalidDataException("Palette strip ended early.");

            if (expanded.Count != pixels)
                throw new InvalidDataException("Palette strip length does not match the page.");

            var expected = (PaletteColors * 3L) + pixels;
            if (raw.Length != expected)
                throw new InvalidDataException("Palette sidecar length does not match the page.");
        }
        catch
        {
            Remove(sidecar);
            throw;
        }
    }

    private readonly record struct PalettePage(int Width, int Height, byte[] Palette, byte[] Strip);

    private static PalettePage ReadPalettePage(Stream stream)
    {
        Span<byte> header = stackalloc byte[8];
        stream.ReadExactly(header);
        if (header[0] != (byte)'I'
            || header[1] != (byte)'I'
            || BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(2, 2)) != 42)
            throw new InvalidDataException("Page TIFF is not a little-endian palette image.");

        stream.Position = BinaryPrimitives.ReadUInt32LittleEndian(header.Slice(4, 4));
        Span<byte> countBytes = stackalloc byte[2];
        stream.ReadExactly(countBytes);
        var count = BinaryPrimitives.ReadUInt16LittleEndian(countBytes);
        var entries = new byte[count * 12];
        stream.ReadExactly(entries);

        var width = 0;
        var height = 0;
        ushort bits = 0;
        ushort compression = 0;
        ushort photometric = 0;
        uint stripOffset = 0;
        ushort samples = 0;
        uint rowsPerStrip = 0;
        uint stripBytes = 0;
        uint colorOffset = 0;
        uint colorCount = 0;
        var seen = 0;
        for (var index = 0; index < count; index++)
        {
            var entry = entries.AsSpan(index * 12, 12);
            var tag = BinaryPrimitives.ReadUInt16LittleEndian(entry);
            var value = BinaryPrimitives.ReadUInt32LittleEndian(entry.Slice(8, 4));
            var n = BinaryPrimitives.ReadUInt32LittleEndian(entry.Slice(4, 4));
            switch (tag)
            {
                case 256:
                    width = checked((int)value);
                    seen |= 1;
                    break;
                case 257:
                    height = checked((int)value);
                    seen |= 2;
                    break;
                case 258:
                    bits = (ushort)value;
                    seen |= 4;
                    break;
                case 259:
                    compression = (ushort)value;
                    seen |= 8;
                    break;
                case 262:
                    photometric = (ushort)value;
                    seen |= 16;
                    break;
                case 273:
                    stripOffset = value;
                    seen |= 32;
                    break;
                case 277:
                    samples = (ushort)value;
                    seen |= 64;
                    break;
                case 278:
                    rowsPerStrip = value;
                    seen |= 128;
                    break;
                case 279:
                    stripBytes = value;
                    seen |= 256;
                    break;
                case 320:
                    colorOffset = value;
                    colorCount = n;
                    seen |= 512;
                    break;
            }
        }

        if (seen != 1023
            || width < 1
            || height < 1
            || bits != 8
            || samples != 1
            || compression != 32773
            || photometric != 3
            || rowsPerStrip != (uint)height
            || stripOffset == 0
            || stripBytes == 0
            || colorOffset == 0
            || colorCount != (uint)(PaletteColors * 3))
            throw new InvalidDataException("Page TIFF is not an 8-bit palette image.");

        var palette = ReadColorMap(stream, colorOffset);
        stream.Position = stripOffset;
        var strip = new byte[stripBytes];
        stream.ReadExactly(strip);
        return new PalettePage(width, height, palette, strip);
    }

    private static byte[] ReadColorMap(Stream stream, uint offset)
    {
        var bytes = new byte[PaletteColors * 3 * 2];
        stream.Position = offset;
        stream.ReadExactly(bytes);
        var palette = new byte[PaletteColors * 3];
        for (var index = 0; index < PaletteColors; index++)
        {
            palette[index * 3] = ColorByte(bytes, index);
            palette[(index * 3) + 1] = ColorByte(bytes, PaletteColors + index);
            palette[(index * 3) + 2] = ColorByte(bytes, (PaletteColors * 2) + index);
        }

        return palette;
    }

    private static byte ColorByte(byte[] data, int index)
    {
        var value = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(index * 2, 2));
        return (byte)(value / 257);
    }

    private static void Remove(string path)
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
}
