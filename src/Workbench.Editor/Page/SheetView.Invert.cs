using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Workbench.Data;

namespace Workbench.Editor;

public partial class SheetView
{
    private static readonly int InvertViewHook = HookInvertView();

    private bool _invertViewArmed;

    private bool _invertWatching;

    private bool _invertApplying;

    private BitmapSource? _invertFrom;

    private BitmapSource? _invertOf;

    private static int HookInvertView()
    {
        EventManager.RegisterClassHandler(
            typeof(SheetView),
            FrameworkElement.LoadedEvent,
            new RoutedEventHandler(OnInvertViewLoaded));
        return 0;
    }

    private static void OnInvertViewLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not SheetView sheet || sheet._invertViewArmed)
            return;

        _ = InvertViewHook;
        sheet._invertViewArmed = true;
        sheet.LayoutUpdated += sheet.OnInvertViewLayout;
        sheet.ApplyPageInvert();
    }

    private void OnInvertViewLayout(object? sender, EventArgs e)
    {
        if (_invertApplying || !WatchInvertImage())
            return;

        LayoutUpdated -= OnInvertViewLayout;
        ApplyPageInvert();
    }

    private bool WatchInvertImage()
    {
        if (_invertWatching || _pageImage is null)
            return _invertWatching;

        _invertWatching = true;
        DependencyPropertyDescriptor
            .FromProperty(Image.SourceProperty, typeof(Image))
            .AddValueChanged(_pageImage, OnInvertImageSource);
        return true;
    }

    private void OnInvertImageSource(object? sender, EventArgs e)
    {
        if (_invertApplying || _pageImage?.Source is not BitmapSource source || ReferenceEquals(source, _invertOf))
            return;

        if (!new AppPreference().ReadInvert())
            return;

        var flipped = InvertPage.Flip(source);
        _invertFrom = source;
        _invertOf = flipped;
        _invertApplying = true;
        try
        {
            _pageImage.Source = flipped;
        }
        finally
        {
            _invertApplying = false;
        }

        ShowInvertCanvas(true);
    }

    public void ApplyPageInvert()
    {
        if (SheetCanvas is null || _invertApplying)
            return;

        WatchInvertImage();
        var on = new AppPreference().ReadInvert();
        _invertApplying = true;
        try
        {
            ShowInvertCanvas(on);
            if (_pageImage is null)
                return;

            if (!on)
            {
                if (_shown is not null && !ReferenceEquals(_pageImage.Source, _shown))
                    _pageImage.Source = _shown;

                _invertFrom = null;
                _invertOf = null;
                return;
            }

            if (_shown is null)
                return;

            if (ReferenceEquals(_invertFrom, _shown) && _invertOf is not null && ReferenceEquals(_pageImage.Source, _invertOf))
                return;

            var flipped = InvertPage.Flip(_shown);
            _invertFrom = _shown;
            _invertOf = flipped;
            _pageImage.Source = flipped;
        }
        finally
        {
            _invertApplying = false;
        }
    }

    private void ShowInvertCanvas(bool on)
    {
        if (SheetCanvas is null)
            return;

        var brush = InvertPage.CanvasBrush(on);
        if (SheetCanvas.Background is SolidColorBrush solid
            && brush is SolidColorBrush next
            && solid.Color == next.Color)
            return;

        SheetCanvas.Background = brush;
    }
}
