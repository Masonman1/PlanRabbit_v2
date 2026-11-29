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

        var premul = pixmap.AlphaType != SKAlphaType.Unpremul;
        var rowBytes = pixmap.RowBytes;
        var width = bitmap.Width;
        var source = new byte[pixmap.GetPixelSpan().Length];
        pixmap.GetPixelSpan().CopyTo(source);
        var image = new Image<Rgba32>(bitmap.Width, bitmap.Height);
        image.ProcessPixelRows(accessor =>
        {
            for (var y = 0; y < accessor.Height; y++)
            {
                var row = accessor.GetRowSpan(y);
                var offset = y * rowBytes;
                for (var x = 0; x < width; x++)
                {
                    var pixel = offset + (x * 4);
                    var alpha = source[pixel + 3];
                    row[x] = new Rgba32(
                        FlattenChannel(source[pixel + 2], alpha, premul),
                        FlattenChannel(source[pixel + 1], alpha, premul),
                        FlattenChannel(source[pixel], alpha, premul),
                        255);
                }
            }
        });
        return image;
    }

    private static byte FlattenChannel(byte channel, byte alpha, bool premul)
    {
        if (alpha == 255)
            return channel;

        if (premul)
            return (byte)Math.Min(255, channel + (255 - alpha));

        return (byte)((channel * alpha + 255 * (255 - alpha) + 127) / 255);
    }

    private static string ChoosePhotometric(Image<Rgba32> image, out IQuantizer? quantizer)
    {
        var buckets = new HashSet<int>();
        var exact = new List<int>();
        image.ProcessPixelRows(accessor =>
        {
            for (var y = 0; y < accessor.Height; y++)
            {
                var row = accessor.GetRowSpan(y);
                for (var x = 0; x < row.Length; x++)
                {
                    var pixel = row[x];
                    var packed = (pixel.R << 16) | (pixel.G << 8) | pixel.B;
                    if (!buckets.Add(packed))
                        continue;

                    exact.Add(packed);
                }
            }
        });

        var options = new QuantizerOptions
        {
            MaxColors = PaletteColors,
            Dither = null
        };
        if (exact.Count <= PaletteColors)
        {
            var colors = new Color[exact.Count];
            for (var index = 0; index < exact.Count; index++)
            {
                var packed = exact[index];
                colors[index] = Color.FromRgb(
                    (byte)((packed >> 16) & 255),
                    (byte)((packed >> 8) & 255),
                    (byte)(packed & 255));
            }

            quantizer = new PaletteQuantizer(colors, options);
        }
        else
        {
            quantizer = new OctreeQuantizer(options);
        }

        return "Palette";
    }
}
