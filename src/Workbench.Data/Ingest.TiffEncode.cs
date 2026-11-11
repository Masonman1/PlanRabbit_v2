using System.Buffers.Binary;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing.Processors.Quantization;

namespace Workbench.Data;

public static partial class Ingest
{
    private const byte NearWhite = 250;

    private static void SaveTiff(Image<Rgba32> image, string path, string photometric, IQuantizer? quantizer)
    {
        SavePaletteTiff(image, path, quantizer);
    }

    private static void SavePaletteTiff(Image<Rgba32> image, string path, IQuantizer? quantizer)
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
        frameQuantizer.BuildPalette(new ExtensivePixelSamplingStrategy(), frame);
        using var quantized = frameQuantizer.QuantizeFrame(frame, frame.Bounds());
        var colors = quantized.Palette.Span;
        var background = frameQuantizer.GetQuantizedColor(new Rgba32(255, 255, 255, 255), out _);
        var palette = WhiteBackground(colors, background);
        var nearWhite = NearWhiteIndices(colors, background);
        var width = frame.Width;
        var row = new byte[width];
        var packed = PackBuffer(width);
        var sidecar = RawPalettePath(path);
        FileStream? raw = null;
        try
        {
            using var stream = OpenTiff(path);
            raw = OpenRawPalette(sidecar);
            WriteRawPalette(raw, palette);
            long stripBytes = 0;
            for (var y = 0; y < frame.Height; y++)
            {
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

                raw.Write(row, 0, row.Length);
                stripBytes += WritePackedRow(stream, row, packed);
            }

            FinishPageTiff(stream, stripBytes, width, frame.Height, PaletteColorMap(palette));
            raw.Dispose();
            raw = null;
        }
        catch
        {
            raw?.Dispose();
            RemoveRawPalette(sidecar);
            throw;
        }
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

    private static void WriteRawPalette(Stream stream, ReadOnlySpan<Rgba32> colors)
    {
        var count = Math.Min(colors.Length, PaletteColors);
        Span<byte> rgb = stackalloc byte[3];
        for (var index = 0; index < PaletteColors; index++)
        {
            if (index < count)
            {
                rgb[0] = colors[index].R;
                rgb[1] = colors[index].G;
                rgb[2] = colors[index].B;
            }
            else
            {
                rgb.Clear();
            }

            stream.Write(rgb);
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

    private static int WritePackedRow(Stream stream, ReadOnlySpan<byte> row, byte[] packed)
    {
        var count = PackBitsRow(row, packed);
        stream.Write(packed, 0, count);
        return count;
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
