using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing.Processors.Quantization;
using SkiaSharp;

namespace Workbench.Data;

public static partial class Ingest
{
    public const int PaletteColors = 256;

    private static Image<Rgba32> FlattenOnWhite(SKBitmap bitmap)
    {
        using var pixmap = bitmap.PeekPixels();
        if (pixmap.ColorType != SKColorType.Bgra8888)
            throw new InvalidOperationException("Renderer bitmap is not Bgra8888.");

        var width = bitmap.Width;
        var height = bitmap.Height;
        var rowBytes = pixmap.RowBytes;
        var source = pixmap.GetPixelSpan();
        var image = new Image<Rgba32>(width, height);
        var frame = image.Frames.RootFrame;
        if (pixmap.AlphaType == SKAlphaType.Opaque)
        {
            for (var y = 0; y < height; y++)
            {
                var row = frame.PixelBuffer.DangerousGetRowSpan(y);
                var offset = y * rowBytes;
                for (var x = 0; x < width; x++)
                {
                    var pixel = offset + (x * 4);
                    row[x] = new Rgba32(source[pixel + 2], source[pixel + 1], source[pixel], 255);
                }
            }

            return image;
        }

        var premul = pixmap.AlphaType != SKAlphaType.Unpremul;
        for (var y = 0; y < height; y++)
        {
            var row = frame.PixelBuffer.DangerousGetRowSpan(y);
            var offset = y * rowBytes;
            for (var x = 0; x < width; x++)
            {
                var pixel = offset + (x * 4);
                var alpha = source[pixel + 3];
                if (alpha == 255)
                {
                    row[x] = new Rgba32(source[pixel + 2], source[pixel + 1], source[pixel], 255);
                }
                else
                {
                    row[x] = new Rgba32(
                        FlattenChannel(source[pixel + 2], alpha, premul),
                        FlattenChannel(source[pixel + 1], alpha, premul),
                        FlattenChannel(source[pixel], alpha, premul),
                        255);
                }
            }
        }

        return image;
    }

    private static byte FlattenChannel(byte channel, byte alpha, bool premul)
    {
        if (premul)
            return (byte)Math.Min(255, channel + (255 - alpha));

        return (byte)((channel * alpha + 255 * (255 - alpha) + 127) / 255);
    }

    private static string ChoosePhotometric(Image<Rgba32> image, out IQuantizer? quantizer)
    {
        _ = image;
        quantizer = new OctreeQuantizer(new QuantizerOptions
        {
            MaxColors = PaletteColors,
            Dither = null
        });
        return "Palette";
    }
}
