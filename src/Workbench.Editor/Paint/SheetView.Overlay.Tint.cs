using System.Globalization;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Workbench.Editor;

public partial class SheetView
{
    private const double OverlayOpacity = 0.45;

    private static BitmapSource? TintOverlay(BitmapSource source, Color color)
    {
        if (source.PixelWidth <= 0 || source.PixelHeight <= 0)
            return null;

        BitmapSource frame = source;
        if (frame.Format != PixelFormats.Bgra32)
        {
            var converted = new FormatConvertedBitmap();
            converted.BeginInit();
            converted.Source = frame;
            converted.DestinationFormat = PixelFormats.Bgra32;
            converted.EndInit();
            frame = converted;
        }

        var width = frame.PixelWidth;
        var height = frame.PixelHeight;
        var stride = checked(width * 4);
        var pixels = new byte[checked(stride * (long)height)];
        frame.CopyPixels(pixels, stride, 0);
        for (var i = 0; i < pixels.Length; i += 4)
        {
            var blue = pixels[i];
            var green = pixels[i + 1];
            var red = pixels[i + 2];
            var alpha = pixels[i + 3];
            var luma = (red * 54 + green * 183 + blue * 19) >> 8;
            var ink = 255 - luma;
            if (alpha < 255)
                ink = ink * alpha / 255;

            var outAlpha = (int)Math.Round(ink * OverlayOpacity);
            pixels[i] = color.B;
            pixels[i + 1] = color.G;
            pixels[i + 2] = color.R;
            pixels[i + 3] = (byte)Math.Clamp(outAlpha, 0, 255);
        }

        if (frame.DpiX <= 0 || !double.IsFinite(frame.DpiX) || frame.DpiY <= 0 || !double.IsFinite(frame.DpiY))
            return null;

        var bitmap = BitmapSource.Create(
            width,
            height,
            frame.DpiX,
            frame.DpiY,
            PixelFormats.Bgra32,
            null,
            pixels,
            stride);
        bitmap.Freeze();
        return bitmap;
    }

    private static bool TryOverlayColor(string text, out Color color)
    {
        color = default;
        if (text.Length != 7 || text[0] != '#')
            return false;

        if (!byte.TryParse(text.AsSpan(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var red))
            return false;

        if (!byte.TryParse(text.AsSpan(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var green))
            return false;

        if (!byte.TryParse(text.AsSpan(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var blue))
            return false;

        color = Color.FromRgb(red, green, blue);
        return true;
    }
}
