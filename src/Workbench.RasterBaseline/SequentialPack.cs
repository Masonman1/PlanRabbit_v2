using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing.Processors.Quantization;
using SkiaSharp;

namespace Workbench.RasterBaseline;

static class SequentialPack
{
    private const int PaletteColors = 256;

    internal readonly record struct PackedPage(byte[] Strip, ushort[] ColorMap);

    internal static PackedPage Pack(SKBitmap bitmap)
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

        using var image = CopyFlattened(pixmap, width, height);
        var quantizer = new WuQuantizer(new QuantizerOptions { Dither = null });
        var frame = image.Frames.RootFrame;
        using var frameQuantizer = quantizer.CreatePixelSpecificQuantizer<Rgba32>(image.Configuration, quantizer.Options);
        using var quantized = frameQuantizer.BuildPaletteAndQuantizeFrame(frame, frame.Bounds());
        return new PackedPage(CopyStrip(quantized, width, height), ColorMap(quantized.Palette.Span));
    }

    private static Image<Rgba32> CopyFlattened(SKPixmap pixmap, int width, int height)
    {
        var opaque = pixmap.AlphaType == SKAlphaType.Opaque;
        var premul = pixmap.AlphaType != SKAlphaType.Unpremul;
        var source = pixmap.GetPixelSpan();
        var rowBytes = pixmap.RowBytes;
        var image = new Image<Rgba32>(width, height);
        var frame = image.Frames.RootFrame;
        for (var y = 0; y < height; y++)
        {
            var row = frame.PixelBuffer.DangerousGetRowSpan(y);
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

                row[x] = new Rgba32(red, green, blue, 255);
            }
        }

        return image;
    }

    private static byte[] CopyStrip(IndexedImageFrame<Rgba32> quantized, int width, int height)
    {
        var strip = new byte[width * height];
        for (var y = 0; y < height; y++)
        {
            var row = quantized.DangerousGetRowSpan(y);
            if (row.Length != width)
                throw new InvalidOperationException("Wu row does not match the raster width.");

            row.CopyTo(strip.AsSpan(y * width, width));
        }

        return strip;
    }

    private static ushort[] ColorMap(ReadOnlySpan<Rgba32> colors)
    {
        if (colors.Length < 1 || colors.Length > PaletteColors)
            throw new InvalidOperationException("Wu palette does not fit an 8-bit TIFF map.");

        var map = new ushort[PaletteColors * 3];
        for (var index = 0; index < colors.Length; index++)
        {
            map[index] = Scale(colors[index].R);
            map[PaletteColors + index] = Scale(colors[index].G);
            map[(PaletteColors * 2) + index] = Scale(colors[index].B);
        }

        return map;
    }

    private static ushort Scale(byte channel)
    {
        return (ushort)(channel * 257);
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
