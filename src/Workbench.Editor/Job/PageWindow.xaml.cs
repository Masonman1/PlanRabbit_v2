using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media.Imaging;
using Workbench.Data;

namespace Workbench.Editor;

public partial class PageWindow : Window
{
    private static PageWindow? _open;

    private string _pageId = "";

    private string _pageName = "";

    internal string PageName => _pageName;

    public PageWindow()
    {
        InitializeComponent();
        Activated += (_, _) =>
        {
            HoldShownPlace();
            MainWindow.FollowPaste(View);
        };
    }

    public static void Open(string pageId, string? name, BitmapSource frame)
    {
        if (string.IsNullOrEmpty(pageId) || frame is null)
            return;

        var window = _open;
        if (window is null)
        {
            window = new PageWindow();
            window.Closed += OnClosed;
            _open = window;
        }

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
        if (sender is PageWindow window)
            MainWindow.PageBannerClosed(window);

        if (ReferenceEquals(_open, sender))
            _open = null;
    }

    private void ClaimClick(object sender, RoutedEventArgs e)
    {
        MainWindow.PageBannerClaim(this);
    }

    private void RelinquishClick(object sender, RoutedEventArgs e)
    {
        MainWindow.PageBannerRelinquish(this);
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
        if (!MainWindow.PageBannerOpened(this))
            ShowToolRole(false);

        MainWindow.FollowPaste(View);
    }

    private void ShowStoredView()
    {
        if (_pageId.Length == 0)
            return;

        try
        {
            View.ShowPageRotation(new PageStore().RotationOf(_pageId));
        }
        catch (Exception)
        {
            View.ShowPageRotation(0);
        }

        try
        {
            View.ShowPageLevel(new PageStore().LevelOf(_pageId));
        }
        catch (Exception)
        {
            View.ShowPageLevel(0);
        }
    }

    // OpenShownPage reloads LastPage when this place differs.
    private void HoldShownPlace()
    {
        typeof(SheetView)
            .GetField("_openPlace", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.SetValue(View, ShownPlace());
    }

    private static string? ShownPlace()
    {
        var pageId = LastPage.ShownPageId;
        if (string.IsNullOrEmpty(pageId) || !JobStore.IsOpen)
            return null;

        string? filePath = null;
        try
        {
            foreach (var page in new PageStore().List())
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

        return MainWindow.SheetPlace(pageId, PagePath(filePath));
    }

    private static string PagePath(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return "";

        var folder = JobStore.OpenFolder;
        if (string.IsNullOrWhiteSpace(folder))
            return "";

        try
        {
            return Path.IsPathRooted(filePath)
                ? Path.GetFullPath(filePath)
                : Path.GetFullPath(Path.Combine(folder, filePath));
        }
        catch (Exception error) when (error is ArgumentException
            or NotSupportedException
            or PathTooLongException
            or IOException)
        {
            return "";
        }
    }
}
