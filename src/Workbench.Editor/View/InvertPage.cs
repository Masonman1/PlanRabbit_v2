using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Workbench.Data;

namespace Workbench.Editor;

public static class InvertPage
{
    public const int NearGray = 24;

    public static Brush CanvasBrush(bool on)
    {
        return on ? Brushes.Black : Brushes.LightGray;
    }

    public static BitmapSource Flip(BitmapSource source)
    {
        if (source.PixelWidth <= 0 || source.PixelHeight <= 0)
            return source;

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
            var max = blue > green ? blue : green;
            if (red > max)
                max = red;

            var min = blue < green ? blue : green;
            if (red < min)
                min = red;

            if (max - min > NearGray)
                continue;

            pixels[i] = (byte)(255 - blue);
            pixels[i + 1] = (byte)(255 - green);
            pixels[i + 2] = (byte)(255 - red);
        }

        var dpiX = frame.DpiX > 0 && double.IsFinite(frame.DpiX) ? frame.DpiX : 96;
        var dpiY = frame.DpiY > 0 && double.IsFinite(frame.DpiY) ? frame.DpiY : 96;
        var bitmap = BitmapSource.Create(
            width,
            height,
            dpiX,
            dpiY,
            PixelFormats.Bgra32,
            null,
            pixels,
            stride);
        bitmap.Freeze();
        return bitmap;
    }
}

public partial class MainWindow
{
    private bool _invertToggleReady;

    private void InvertLoaded(object sender, RoutedEventArgs e)
    {
        if (_invertToggleReady || InvertItem is null)
            return;

        _invertToggleReady = true;
        var on = new AppPreference().ReadInvert();
        if (InvertItem.IsChecked != on)
            InvertItem.IsChecked = on;

        ApplyInvertToSheets();
    }

    private void InvertClick(object sender, RoutedEventArgs e)
    {
        new AppPreference().WriteInvert(InvertItem.IsChecked == true);
        ApplyInvertToSheets();
    }

    private void ApplyInvertToSheets()
    {
        foreach (var tab in _sheetTabsOpen)
            tab.View.ApplyPageInvert();

        _sheetStandby?.ApplyPageInvert();
    }
}
