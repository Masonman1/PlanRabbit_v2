using System.Buffers.Binary;

namespace Workbench.RasterBaseline;

static class PaletteTiff
{
    internal static void Write(string path, int width, int height, ReadOnlySpan<byte> strip, ReadOnlySpan<ushort> colorMap)
    {
        if (width < 1 || height < 1)
            throw new InvalidOperationException("TIFF size is not positive.");

        if (colorMap.Length != 768)
            throw new InvalidOperationException("Palette color map is not 256 RGB entries.");

        if (strip.Length > int.MaxValue)
            throw new InvalidOperationException("Packed strip does not fit in one TIFF strip.");

        using var stream = new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.None);
        Span<byte> header = stackalloc byte[8];
        header[0] = (byte)'I';
        header[1] = (byte)'I';
        BinaryPrimitives.WriteUInt16LittleEndian(header[2..], 42);
        stream.Write(header);
        stream.Write(strip);
        if ((stream.Position & 1) != 0)
            stream.WriteByte(0);

        if (stream.Position > uint.MaxValue)
            throw new InvalidOperationException("TIFF is larger than the IFD offset allows.");

        var ifdOffset = (uint)stream.Position;
        var entries = Entries(width, height, strip.Length, colorMap);
        var dataAt = ifdOffset + 2 + ((uint)entries.Count * 12) + 4;
        Span<byte> scratch = stackalloc byte[4];
        WriteUInt16(stream, (ushort)entries.Count, scratch);
        foreach (var entry in entries)
        {
            var value = entry.Data is null ? entry.Value : dataAt;
            WriteUInt16(stream, entry.Tag, scratch);
            WriteUInt16(stream, entry.Type, scratch);
            WriteUInt32(stream, entry.Count, scratch);
            WriteUInt32(stream, value, scratch);
            if (entry.Data is not null)
                dataAt += (uint)entry.Data.Length + (uint)(entry.Data.Length & 1);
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

    internal static void Check(string path, int width, int height, int stripLength)
    {
        using var stream = File.OpenRead(path);
        Span<byte> header = stackalloc byte[8];
        stream.ReadExactly(header);
        if (header[0] != (byte)'I' || header[1] != (byte)'I')
            throw new InvalidDataException("TIFF is not little-endian.");

        if (BinaryPrimitives.ReadUInt16LittleEndian(header[2..]) != 42)
            throw new InvalidDataException("TIFF magic is not 42.");

        var ifd = BinaryPrimitives.ReadUInt32LittleEndian(header[4..]);
        stream.Position = ifd;
        Span<byte> countBytes = stackalloc byte[2];
        stream.ReadExactly(countBytes);
        var count = BinaryPrimitives.ReadUInt16LittleEndian(countBytes);
        uint imageWidth = 0;
        uint imageHeight = 0;
        uint bits = 0;
        uint compression = 0;
        uint photometric = 0;
        uint stripOffset = 0;
        uint samples = 0;
        uint rows = 0;
        uint stripBytes = 0;
        uint xNumerator = 0;
        uint xDenominator = 0;
        uint yNumerator = 0;
        uint yDenominator = 0;
        uint planar = 0;
        uint resolutionUnit = 0;
        var sawMap = false;
        Span<byte> entry = stackalloc byte[12];
        for (var index = 0; index < count; index++)
        {
            stream.ReadExactly(entry);
            var tag = BinaryPrimitives.ReadUInt16LittleEndian(entry);
            var value = BinaryPrimitives.ReadUInt32LittleEndian(entry[8..]);
            var valueCount = BinaryPrimitives.ReadUInt32LittleEndian(entry[4..]);
            switch (tag)
            {
                case 256:
                    imageWidth = value;
                    break;
                case 257:
                    imageHeight = value;
                    break;
                case 258:
                    bits = value & 0xFFFF;
                    break;
                case 259:
                    compression = value & 0xFFFF;
                    break;
                case 262:
                    photometric = value & 0xFFFF;
                    break;
                case 273:
                    stripOffset = value;
                    break;
                case 277:
                    samples = value & 0xFFFF;
                    break;
                case 278:
                    rows = value;
                    break;
                case 279:
                    stripBytes = value;
                    break;
                case 282:
                    ReadRational(stream, value, out xNumerator, out xDenominator);
                    break;
                case 283:
                    ReadRational(stream, value, out yNumerator, out yDenominator);
                    break;
                case 284:
                    planar = value & 0xFFFF;
                    break;
                case 296:
                    resolutionUnit = value & 0xFFFF;
                    break;
                case 320:
                    sawMap = valueCount == 768;
                    break;
            }
        }

        if (imageWidth != (uint)width || imageHeight != (uint)height)
            throw new InvalidDataException("TIFF size does not match the raster.");

        if (bits != 8 || samples != 1 || planar != 1)
            throw new InvalidDataException("TIFF is not an 8-bit single-channel image.");

        if (compression != 32773)
            throw new InvalidDataException("TIFF compression is not PackBits.");

        if (photometric != 3 || !sawMap)
            throw new InvalidDataException("TIFF is not a palette image.");

        if (stripOffset != 8 || stripBytes != (uint)stripLength || rows != (uint)height)
            throw new InvalidDataException("TIFF strip does not match the packed bytes.");

        if (xNumerator != 200 || xDenominator != 1 || yNumerator != 200 || yDenominator != 1 || resolutionUnit != 2)
            throw new InvalidDataException("TIFF resolution is not 200 DPI.");

        stream.Position = stripOffset;
        var packed = new byte[stripLength];
        stream.ReadExactly(packed);
        if (UnpackedCount(packed) != (long)width * height)
            throw new InvalidDataException("PackBits does not expand to the raster size.");
    }

    private static List<IfdEntry> Entries(int width, int height, int stripLength, ReadOnlySpan<ushort> colorMap)
    {
        return
        [
            Long(256, (uint)width),
            Long(257, (uint)height),
            Short(258, 8),
            Short(259, 32773),
            Short(262, 3),
            Long(273, 8),
            Short(277, 1),
            Long(278, (uint)height),
            Long(279, (uint)stripLength),
            Rational(282, 200),
            Rational(283, 200),
            Short(284, 1),
            Short(296, 2),
            Shorts(320, colorMap)
        ];
    }

    private static IfdEntry Short(ushort tag, ushort value)
    {
        return new IfdEntry(tag, 3, 1, value, null);
    }

    private static IfdEntry Long(ushort tag, uint value)
    {
        return new IfdEntry(tag, 4, 1, value, null);
    }

    private static IfdEntry Rational(ushort tag, int numerator)
    {
        var data = new byte[8];
        BinaryPrimitives.WriteUInt32LittleEndian(data, (uint)numerator);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(4), 1);
        return new IfdEntry(tag, 5, 1, 0, data);
    }

    private static IfdEntry Shorts(ushort tag, ReadOnlySpan<ushort> values)
    {
        var data = new byte[values.Length * 2];
        for (var index = 0; index < values.Length; index++)
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(index * 2), values[index]);

        return new IfdEntry(tag, 3, (uint)values.Length, 0, data);
    }

    private static void ReadRational(Stream stream, uint offset, out uint numerator, out uint denominator)
    {
        var at = stream.Position;
        stream.Position = offset;
        Span<byte> data = stackalloc byte[8];
        stream.ReadExactly(data);
        numerator = BinaryPrimitives.ReadUInt32LittleEndian(data);
        denominator = BinaryPrimitives.ReadUInt32LittleEndian(data[4..]);
        stream.Position = at;
    }

    private static long UnpackedCount(ReadOnlySpan<byte> packed)
    {
        long count = 0;
        var source = 0;
        while (source < packed.Length)
        {
            var header = (sbyte)packed[source++];
            if (header >= 0)
            {
                var literal = header + 1;
                if (source + literal > packed.Length)
                    throw new InvalidDataException("PackBits literal runs past the strip.");

                source += literal;
                count += literal;
            }
            else if (header != -128)
            {
                if (source >= packed.Length)
                    throw new InvalidDataException("PackBits replicate runs past the strip.");

                source++;
                count += 1 - header;
            }
        }

        return count;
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

    private readonly record struct IfdEntry(ushort Tag, ushort Type, uint Count, uint Value, byte[]? Data);
}
