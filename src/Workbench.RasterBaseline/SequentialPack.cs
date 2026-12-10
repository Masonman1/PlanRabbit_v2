using SkiaSharp;

namespace Workbench.RasterBaseline;

static class SequentialPack
{
    internal static ushort[] ColorMap()
    {
        var map = new ushort[768];
        for (var red = 0; red < 6; red++)
        {
            for (var green = 0; green < 6; green++)
            {
                for (var blue = 0; blue < 6; blue++)
                {
                    var index = (red * 36) + (green * 6) + blue;
                    map[index] = Scale(red);
                    map[256 + index] = Scale(green);
                    map[512 + index] = Scale(blue);
                }
            }
        }

        return map;
    }

    internal static byte[] Pack(SKBitmap bitmap)
    {
        using var pixmap = bitmap.PeekPixels();
        if (pixmap.ColorType != SKColorType.Bgra8888)
            throw new InvalidOperationException("Renderer bitmap is not Bgra8888.");

        var width = bitmap.Width;
        var height = bitmap.Height;
        if (width < 1 || height < 1)
            throw new InvalidOperationException("Renderer bitmap is empty.");

        var opaque = pixmap.AlphaType == SKAlphaType.Opaque;
        var premul = pixmap.AlphaType != SKAlphaType.Unpremul;
        var source = pixmap.GetPixelSpan();
        var rowBytes = pixmap.RowBytes;
        var row = new byte[width];
        var packedRow = new byte[width * 2];
        using var strip = new MemoryStream();
        for (var y = 0; y < height; y++)
        {
            var offset = y * rowBytes;
            for (var x = 0; x < width; x++)
            {
                var pixel = offset + (x * 4);
                byte red;
                byte green;
                byte blue;
                if (opaque)
                {
                    red = source[pixel + 2];
                    green = source[pixel + 1];
                    blue = source[pixel];
                }
                else
                {
                    var alpha = source[pixel + 3];
                    red = Flatten(source[pixel + 2], alpha, premul);
                    green = Flatten(source[pixel + 1], alpha, premul);
                    blue = Flatten(source[pixel], alpha, premul);
                }

                row[x] = (byte)Index(red, green, blue);
            }

            var count = PackRow(row, packedRow);
            strip.Write(packedRow, 0, count);
        }

        return strip.ToArray();
    }

    private static int Index(byte red, byte green, byte blue)
    {
        return (Level(red) * 36) + (Level(green) * 6) + Level(blue);
    }

    private static int Level(byte channel)
    {
        return ((channel * 5) + 127) / 255;
    }

    private static ushort Scale(int level)
    {
        return (ushort)((level * 255 / 5) * 257);
    }

    private static byte Flatten(byte channel, byte alpha, bool premul)
    {
        if (alpha == 255)
            return channel;

        if (premul)
            return (byte)Math.Min(255, channel + (255 - alpha));

        return (byte)((channel * alpha + 255 * (255 - alpha) + 127) / 255);
    }

    private static int PackRow(ReadOnlySpan<byte> row, Span<byte> packed)
    {
        var source = 0;
        var written = 0;
        while (source < row.Length)
        {
            var value = row[source];
            var run = 1;
            var runLimit = Math.Min(row.Length, source + 128);
            for (var index = source + 1; index < runLimit && row[index] == value; index++)
                run++;

            if (run >= 2)
            {
                packed[written] = unchecked((byte)(1 - run));
                packed[written + 1] = value;
                written += 2;
                source += run;
                continue;
            }

            var literal = 1;
            source++;
            while (literal < 128 && source < row.Length)
            {
                if (source + 1 < row.Length && row[source] == row[source + 1])
                    break;

                source++;
                literal++;
            }

            packed[written] = (byte)(literal - 1);
            row.Slice(source - literal, literal).CopyTo(packed[(written + 1)..]);
            written += literal + 1;
        }

        return written;
    }
}
