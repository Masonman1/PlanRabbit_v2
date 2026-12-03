using System.Reflection;
using System.Windows;
using System.Windows.Media.Imaging;
using Workbench.Data;

namespace Workbench.Editor;

public partial class PageWindow : Window
{
    private MainWindow? _host;

    private string _pageId = "";

    private string _pageName = "";

    private string _folder = "";

    internal string PageName => _pageName;

    public PageWindow()
    {
        InitializeComponent();
        Activated += (_, _) =>
        {
            HoldShownPlace();
            MainWindow.FollowPaste(_host, View);
        };
    }

    public static void Open(MainWindow host, PageWindow? window, string folder, string pageId, string? name, BitmapSource frame)
    {
        if (host is null || string.IsNullOrEmpty(pageId) || frame is null)
            return;

        if (window is null)
        {
            window = new PageWindow();
            window.Closed += OnClosed;
            host.AttachPageWindow(window);
        }

        window._host = host;
        window._folder = folder ?? "";
        window.View._folder = window._folder;
        window.ShowPage(pageId, name, frame);
        if (!window.IsVisible)
        {
            window.Show();
            return;
        }

        if (window.WindowState == WindowState.Minimized)
            window.WindowState = WindowState.Normal;

        window.Activate();
    }

    private static void OnClosed(object? sender, EventArgs e)
    {
        if (sender is not PageWindow window)
            return;

        MainWindow.PageBannerClosed(window._host, window);
        window._host?.DetachPageWindow(window);
        window._host = null;
    }

    private void ClaimClick(object sender, RoutedEventArgs e)
    {
        MainWindow.PageBannerClaim(_host, this);
    }

    private void RelinquishClick(object sender, RoutedEventArgs e)
    {
        MainWindow.PageBannerRelinquish(_host, this);
    }

    internal void ShowToolRole(bool live)
    {
        var role = live ? "Live" : "Viewing";
        var title = _pageName.Length == 0 ? role : role + " \u2014 " + _pageName;
        if (!string.Equals(Title, title, StringComparison.Ordinal))
            Title = title;
    }

    private void ShowPage(string pageId, string? name, BitmapSource frame)
    {
        _pageName = name ?? "";
        _pageId = pageId;
        View.PasteShownPage(_pageId);
        HoldShownPlace();
        View.ApplyTemplate();
        View.ShowPageBitmap(frame);
        ShowStoredView();
        UpdateLayout();
        View.FitRaster();
        if (!MainWindow.PageBannerOpened(_host, this))
            ShowToolRole(false);

        MainWindow.FollowPaste(_host, View);
    }

    private void ShowStoredView()
    {
        if (_pageId.Length == 0)
            return;

        var folder = _folder;
        try
        {
            View.ShowPageRotation(new PageStore().RotationOfFor(folder, _pageId));
        }
        catch (Exception)
        {
            View.ShowPageRotation(0);
        }

        try
        {
            View.ShowPageLevel(new PageStore().LevelOfFor(folder, _pageId));
        }
        catch (Exception)
        {
            View.ShowPageLevel(0);
        }
    }

    // OpenShownPage reloads when this place differs from the main window tab.
    private void HoldShownPlace()
    {
        typeof(SheetView)
            .GetField("_openPlace", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.SetValue(View, ShownPlace());
    }

    private string? ShownPlace()
    {
        var folder = _folder;
        var pageId = _host is null ? "" : LastPage.ShownPage(_host.Session, folder, _host.ShownTabPageId());
        if (string.IsNullOrEmpty(pageId) || folder.Length == 0)
            return null;

        string? filePath = null;
        try
        {
            foreach (var page in new PageStore().ListFor(folder))
            {
                if (page.Id != pageId)
                    continue;

                filePath = page.FilePath;
                break;
            }
        }
        catch (Exception)
        {
            return null;
        }

        return MainWindow.SheetPlace(pageId, JobStore.JobFileFor(folder, filePath));
    }
}
