using System.Windows;
using System.Windows.Media;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private GeometryPoint ViewToPage(Point view)
    {
        if (_pageImage?.RenderTransform?.Inverse is GeneralTransform inverse)
        {
            var page = inverse.Transform(view);
            if (double.IsFinite(page.X) && double.IsFinite(page.Y))
                return new GeometryPoint(page.X, page.Y);
        }

        ReadCalibrateView(out var scale, out var offsetX, out var offsetY);
        return new GeometryPoint((view.X - offsetX) / scale, (view.Y - offsetY) / scale);
    }

    public string ScalePageId()
    {
        var pageId = LastPage.ShownPage(MainShownTabPageId());
        if (!string.IsNullOrEmpty(pageId))
            return pageId;

        return ScalePageIdFromPlace(_openPlace);
    }

    private string MainShownTabPageId()
    {
        if (HostWindow() is MainWindow host)
            return host.ShownTabPageId();

        if (Window.GetWindow(this) is MainWindow window)
            return window.ShownTabPageId();

        if (Application.Current?.MainWindow is MainWindow main)
            return main.ShownTabPageId();

        return "";
    }

    private static string ScalePageIdFromPlace(string? place)
    {
        if (string.IsNullOrEmpty(place))
            return "";

        var split = place.IndexOf('\n');
        if (split <= 0)
            return "";

        return place.Substring(0, split);
    }
}
