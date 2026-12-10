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

        if ((long)width * height > int.MaxValue)
            throw new InvalidOperationException("Uncompressed strip does not fit in one TIFF strip.");

        var opaque = pixmap.AlphaType == SKAlphaType.Opaque;
        var premul = pixmap.AlphaType != SKAlphaType.Unpremul;
        var source = pixmap.GetPixelSpan();
        var rowBytes = pixmap.RowBytes;
        var strip = new byte[width * height];
        for (var y = 0; y < height; y++)
        {
            var offset = y * rowBytes;
            var dest = y * width;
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

                strip[dest + x] = (byte)Index(red, green, blue);
            }
        }

        return strip;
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
}
