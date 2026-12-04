using System.Buffers.Binary;

namespace Workbench.Data;

public static partial class Ingest
{
    public static string RawPalettePath(string tiffPath)
    {
        return tiffPath + ".raw";
    }

    private static FileStream OpenRawPalette(string path)
    {
        return new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
    }

    private static void WriteRawPalette(string tiffPath)
    {
        var sidecar = RawPalettePath(tiffPath);
        try
        {
            using var tiff = new FileStream(tiffPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            var page = ReadPalettePage(tiff);
            using var raw = OpenRawPalette(sidecar);
            raw.Write(page.Palette);
            var pixels = (long)page.Width * page.Height;
            UnpackPackBits(page.Strip, raw, pixels);
            var expected = (PaletteColors * 3L) + pixels;
            if (raw.Length != expected)
                throw new InvalidDataException("Palette sidecar length does not match the page.");
        }
        catch
        {
            RemoveRawPalette(sidecar);
            throw;
        }
    }

    private readonly record struct PalettePage(int Width, int Height, byte[] Palette, byte[] Strip);

    private static PalettePage ReadPalettePage(Stream stream)
    {
        Span<byte> header = stackalloc byte[8];
        ReadExact(stream, header);
        if (header[0] != (byte)'I'
            || header[1] != (byte)'I'
            || BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(2, 2)) != 42)
            throw new InvalidDataException("Page TIFF is not a little-endian palette image.");

        stream.Position = BinaryPrimitives.ReadUInt32LittleEndian(header.Slice(4, 4));
        Span<byte> countBytes = stackalloc byte[2];
        ReadExact(stream, countBytes);
        var count = BinaryPrimitives.ReadUInt16LittleEndian(countBytes);
        var entries = new byte[count * 12];
        ReadExact(stream, entries);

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
        ReadExact(stream, strip);
        return new PalettePage(width, height, palette, strip);
    }

    private static byte[] ReadColorMap(Stream stream, uint offset)
    {
        var bytes = new byte[PaletteColors * 3 * 2];
        stream.Position = offset;
        ReadExact(stream, bytes);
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

    private static void UnpackPackBits(ReadOnlySpan<byte> packed, Stream destination, long expected)
    {
        long written = 0;
        var index = 0;
        Span<byte> run = stackalloc byte[128];
        while (index < packed.Length)
        {
            var control = (sbyte)packed[index];
            index++;
            if (control >= 0)
            {
                var count = control + 1;
                if (index > packed.Length - count)
                    throw new InvalidDataException("Palette strip ended early.");

                destination.Write(packed.Slice(index, count));
                index += count;
                written += count;
                continue;
            }

            if (control == -128)
                continue;

            var repeat = 1 - control;
            if (index >= packed.Length)
                throw new InvalidDataException("Palette strip ended early.");

            var value = packed[index];
            index++;
            run[..repeat].Fill(value);
            destination.Write(run[..repeat]);
            written += repeat;
        }

        if (written != expected)
            throw new InvalidDataException("Palette strip length does not match the page.");
    }

    private static void ReadExact(Stream stream, Span<byte> buffer)
    {
        var filled = 0;
        while (filled < buffer.Length)
        {
            var count = stream.Read(buffer.Slice(filled));
            if (count == 0)
                throw new EndOfStreamException("Page TIFF ended early.");

            filled += count;
        }
    }

    private static void RemoveRawPalette(string path)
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
