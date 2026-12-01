using System.Buffers.Binary;
using System.Diagnostics;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing.Processors.Quantization;

namespace Workbench.Data;

public static partial class Ingest
{
    private const byte NearWhite = 250;

    private readonly record struct PaletteTiffTiming(long QuantizeMs, long TiffMs);

    private static PaletteTiffTiming SaveTiff(Image<Rgba32> image, string path, string photometric, IQuantizer? quantizer)
    {
        return SavePaletteTiff(image, path, quantizer);
    }

    private static PaletteTiffTiming SavePaletteTiff(Image<Rgba32> image, string path, IQuantizer? quantizer)
    {
        if (quantizer is null)
            throw new InvalidOperationException("Raster process returned no photometric.");

        var frame = image.Frames.RootFrame;
        using var frameQuantizer = quantizer.CreatePixelSpecificQuantizer<Rgba32>(
            image.Configuration,
            new QuantizerOptions
            {
                MaxColors = PaletteColors
            });
        var quantize = Stopwatch.StartNew();
        frameQuantizer.BuildPalette(new DefaultPixelSamplingStrategy(), frame);
        using var quantized = frameQuantizer.QuantizeFrame(frame, frame.Bounds());
        quantize.Stop();
        var tiff = Stopwatch.StartNew();
        var colors = quantized.Palette.Span;
        var background = frameQuantizer.GetQuantizedColor(new Rgba32(255, 255, 255, 255), out _);
        var palette = WhiteBackground(colors, background);
        var nearWhite = NearWhiteIndices(colors, background);
        var width = frame.Width;
        var height = frame.Height;
        var packedRows = new byte[height][];
        var packedCounts = new int[height];
        var cap = Environment.ProcessorCount - 1;
        if (cap < 1)
            cap = 1;

        Parallel.For(
            0,
            height,
            new ParallelOptions { MaxDegreeOfParallelism = cap },
            y =>
            {
                var packed = RemapAndPackRow(frame, quantized, nearWhite, background, y);
                packedRows[y] = packed.Bytes;
                packedCounts[y] = packed.Count;
            });

        using var stream = OpenTiff(path);
        long stripBytes = 0;
        for (var y = 0; y < height; y++)
        {
            var count = packedCounts[y];
            stream.Write(packedRows[y], 0, count);
            stripBytes += count;
        }

        FinishPageTiff(stream, stripBytes, width, height, PaletteColorMap(palette));
        tiff.Stop();
        return new PaletteTiffTiming(quantize.ElapsedMilliseconds, tiff.ElapsedMilliseconds);
    }

    private readonly record struct PackedRow(byte[] Bytes, int Count);

    private static PackedRow RemapAndPackRow(
        ImageFrame<Rgba32> frame,
        IndexedImageFrame<Rgba32> quantized,
        bool[] nearWhite,
        byte background,
        int y)
    {
        var width = frame.Width;
        var row = new byte[width];
        var packed = PackBuffer(width);
        var pixels = frame.PixelBuffer.DangerousGetRowSpan(y);
        var indices = quantized.DangerousGetRowSpan(y);
        for (var x = 0; x < width; x++)
        {
            var pixel = pixels[x];
            var slot = indices[x];
            if (IsNearWhite(pixel) || nearWhite[slot])
                slot = background;

            row[x] = slot;
        }

        return new PackedRow(packed, PackBitsRow(row, packed));
    }

    private static Rgba32[] WhiteBackground(ReadOnlySpan<Rgba32> colors, byte background)
    {
        var palette = new Rgba32[PaletteColors];
        var count = Math.Min(colors.Length, PaletteColors);
        for (var index = 0; index < count; index++)
            palette[index] = colors[index];

        palette[background] = new Rgba32(255, 255, 255, 255);
        return palette;
    }

    private static bool[] NearWhiteIndices(ReadOnlySpan<Rgba32> colors, byte background)
    {
        var nearWhite = new bool[PaletteColors];
        var count = Math.Min(colors.Length, PaletteColors);
        for (var index = 0; index < count; index++)
        {
            if (IsNearWhite(colors[index]))
                nearWhite[index] = true;
        }

        nearWhite[background] = false;
        return nearWhite;
    }

    private static bool IsNearWhite(Rgba32 pixel)
    {
        return pixel.R >= NearWhite && pixel.G >= NearWhite && pixel.B >= NearWhite;
    }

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

    private static ushort[] PaletteColorMap(ReadOnlySpan<Rgba32> colors)
    {
        var map = new ushort[PaletteColors * 3];
        var count = Math.Min(colors.Length, PaletteColors);
        for (var index = 0; index < count; index++)
        {
            map[index] = (ushort)(colors[index].R * 257);
            map[PaletteColors + index] = (ushort)(colors[index].G * 257);
            map[(PaletteColors * 2) + index] = (ushort)(colors[index].B * 257);
        }

        return map;
    }

    private static FileStream OpenTiff(string path)
    {
        var stream = new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.None);
        Span<byte> header = stackalloc byte[8];
        header[0] = 0x49;
        header[1] = 0x49;
        header[2] = 42;
        stream.Write(header);
        return stream;
    }

    private static byte[] PackBuffer(int bytesPerRow)
    {
        return new byte[bytesPerRow + ((bytesPerRow + 126) / 127) + 1];
    }

    private static int PackBitsRow(ReadOnlySpan<byte> row, Span<byte> packed)
    {
        const int maxRun = 127;
        var source = 0;
        var written = 0;
        var literal = 0;
        while (source < row.Length)
        {
            if (IsReplicate(row, source))
            {
                if (literal > 0)
                {
                    WriteLiteral(row, source, literal, packed, written);
                    written += literal + 1;
                    literal = 0;
                }

                var run = RunLength(row, source, maxRun);
                WriteRepeat(row, source, run, packed, written);
                written += 2;
                source += run;
                continue;
            }

            literal++;
            source++;
            if (literal >= maxRun)
            {
                WriteLiteral(row, source, literal, packed, written);
                written += literal + 1;
                literal = 0;
            }
        }

        if (literal > 0)
        {
            WriteLiteral(row, source, literal, packed, written);
            written += literal + 1;
        }

        return written;
    }

    private static bool IsReplicate(ReadOnlySpan<byte> row, int start)
    {
        var value = row[start];
        var matches = 0;
        for (var index = start + 1; index < row.Length; index++)
        {
            if (row[index] != value)
                break;

            matches++;
            if (matches >= 2)
                return true;
        }

        return false;
    }

    private static int RunLength(ReadOnlySpan<byte> row, int start, int maxRun)
    {
        var value = row[start];
        var count = 1;
        for (var index = start + 1; index < row.Length && count < maxRun; index++)
        {
            if (row[index] != value)
                break;

            count++;
        }

        return count;
    }

    private static void WriteLiteral(ReadOnlySpan<byte> row, int end, int length, Span<byte> packed, int at)
    {
        packed[at] = (byte)(length - 1);
        row.Slice(end - length, length).CopyTo(packed[(at + 1)..]);
    }

    private static void WriteRepeat(ReadOnlySpan<byte> row, int start, int length, Span<byte> packed, int at)
    {
        packed[at] = (byte)(sbyte)(1 - length);
        packed[at + 1] = row[start];
    }

    private static void FinishPageTiff(
        Stream stream,
        long stripBytes,
        int width,
        int height,
        ushort[] colorMap)
    {
        if ((stream.Position & 1) != 0)
            stream.WriteByte(0);

        var ifdOffset = (uint)stream.Position;
        var entries = new List<IfdEntry>(14);
        entries.Add(LongEntry(256, (uint)width));
        entries.Add(LongEntry(257, (uint)height));
        entries.Add(ShortEntry(258, 8));
        entries.Add(ShortEntry(259, 32773));
        entries.Add(ShortEntry(262, 3));
        entries.Add(LongEntry(273, 8));
        entries.Add(ShortEntry(277, 1));
        entries.Add(LongEntry(278, (uint)height));
        entries.Add(LongEntry(279, (uint)stripBytes));
        entries.Add(RationalEntry(282, Dpi));
        entries.Add(RationalEntry(283, Dpi));
        entries.Add(ShortEntry(284, 1));
        entries.Add(ShortEntry(296, 2));
        entries.Add(ShortsEntry(320, colorMap));

        var dataAt = (uint)(ifdOffset + 2 + (entries.Count * 12) + 4);
        for (var index = 0; index < entries.Count; index++)
        {
            var entry = entries[index];
            if (entry.Data is null)
                continue;

            entries[index] = entry with { Inline = dataAt };
            dataAt += (uint)(entry.Data.Length + (entry.Data.Length & 1));
        }

        Span<byte> scratch = stackalloc byte[4];
        WriteUInt16(stream, (ushort)entries.Count, scratch);
        foreach (var entry in entries)
        {
            WriteUInt16(stream, entry.Tag, scratch);
            WriteUInt16(stream, entry.Type, scratch);
            WriteUInt32(stream, entry.Count, scratch);
            WriteUInt32(stream, entry.Inline, scratch);
        }

        WriteUInt32(stream, 0, scratch);
        foreach (var entry in entries)
        {
            if (entry.Data is null)
                continue;

            stream.Write(entry.Data);
            if ((entry.Data.Length & 1) != 0)
                stream.WriteByte(0);
        }

        stream.Position = 4;
        WriteUInt32(stream, ifdOffset, scratch);
    }

    private static IfdEntry ShortEntry(ushort tag, ushort value)
    {
        return new IfdEntry(tag, 3, 1, value, null);
    }

    private static IfdEntry LongEntry(ushort tag, uint value)
    {
        return new IfdEntry(tag, 4, 1, value, null);
    }

    private static IfdEntry RationalEntry(ushort tag, int numerator)
    {
        var data = new byte[8];
        BinaryPrimitives.WriteUInt32LittleEndian(data, (uint)numerator);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(4), 1);
        return new IfdEntry(tag, 5, 1, 0, data);
    }

    private static IfdEntry ShortsEntry(ushort tag, ushort[] values)
    {
        var data = new byte[values.Length * 2];
        for (var index = 0; index < values.Length; index++)
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(index * 2), values[index]);

        return new IfdEntry(tag, 3, (uint)values.Length, 0, data);
    }

    private static void WriteUInt16(Stream stream, ushort value, Span<byte> scratch)
    {
        BinaryPrimitives.WriteUInt16LittleEndian(scratch, value);
        stream.Write(scratch[..2]);
    }

    private static void WriteUInt32(Stream stream, uint value, Span<byte> scratch)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(scratch, value);
        stream.Write(scratch);
    }

    private readonly record struct IfdEntry(ushort Tag, ushort Type, uint Count, uint Inline, byte[]? Data);
}
