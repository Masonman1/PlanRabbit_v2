using System.Windows;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    private GeometryPoint ViewToPage(Point view)
    {
        return default;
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
