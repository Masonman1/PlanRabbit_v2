using System.Windows;
using System.Windows.Media;

namespace Workbench.Editor;

public partial class MainWindow
{
    private static MainWindow? _pageBannerHost;

    private PageWindow? _pageBannerWindow;

    private bool _pageBannerWindowOwns;

    private bool _pageBannerHooked;

    private bool _pageBannerApplying;

    // The banner is the authority for which sheet receives tools.
    internal SheetView? PageBannerSheet()
    {
        if (!_pageBannerWindowOwns)
            return null;

        return _pageBannerWindow?.View;
    }

    internal static bool PageBannerOpened(PageWindow window)
    {
        var host = PageBannerHost();
        if (host is null)
            return false;

        var same = ReferenceEquals(host._pageBannerWindow, window);
        host._pageBannerWindow = window;
        if (!same)
            host._pageBannerWindowOwns = false;

        host.ApplyPageBanner();
        return true;
    }

    internal static void PageBannerClosed(PageWindow window)
    {
        var host = PageBannerHost();
        if (host is null || !ReferenceEquals(host._pageBannerWindow, window))
            return;

        host._pageBannerWindow = null;
        host._pageBannerWindowOwns = false;
        host.ApplyPageBanner();
    }

    internal static void PageBannerClaim(PageWindow window)
    {
        var host = PageBannerHost();
        if (host is null || !ReferenceEquals(host._pageBannerWindow, window))
            return;

        host._pageBannerWindowOwns = true;
        host.ApplyPageBanner();
    }

    internal static void PageBannerRelinquish(PageWindow window)
    {
        var host = PageBannerHost();
        if (host is null || !ReferenceEquals(host._pageBannerWindow, window))
            return;

        host._pageBannerWindowOwns = false;
        host.ApplyPageBanner();
    }

    private void PageBannerLoaded(object sender, RoutedEventArgs e)
    {
        _pageBannerHost = this;
        if (!_pageBannerHooked)
        {
            _pageBannerHooked = true;
            Closed += PageBannerHostClosed;
        }

        ApplyPageBanner();
    }

    private void ClaimBackClick(object sender, RoutedEventArgs e)
    {
        _pageBannerWindowOwns = false;
        ApplyPageBanner();
    }

    private static MainWindow? PageBannerHost()
    {
        if (_pageBannerHost is not null)
            return _pageBannerHost;

        if (Application.Current?.MainWindow is MainWindow main)
            _pageBannerHost = main;

        return _pageBannerHost;
    }

    private void PageBannerHostClosed(object? sender, EventArgs e)
    {
        if (ReferenceEquals(_pageBannerHost, this))
            _pageBannerHost = null;
    }

    private void ApplyPageBanner()
    {
        if (_pageBannerApplying || PageBanner is null || PageBannerText is null)
            return;

        _pageBannerApplying = true;
        try
        {
            var open = _pageBannerWindow is not null;
            if (!open)
            {
                if (PageBanner.Visibility != Visibility.Collapsed)
                    PageBanner.Visibility = Visibility.Collapsed;

                return;
            }

            var owns = _pageBannerWindowOwns;
            var name = owns ? _pageBannerWindow!.PageName : PageBannerTabName();
            var text = (owns ? "Other window \u2014 " : "This tab \u2014 ") + name;
            if (!string.Equals(PageBannerText.Text, text, StringComparison.Ordinal))
                PageBannerText.Text = text;

            var color = owns ? Brushes.Red : Brushes.Green;
            if (!ReferenceEquals(PageBannerText.Foreground, color))
                PageBannerText.Foreground = color;

            if (PageBanner.Visibility != Visibility.Visible)
                PageBanner.Visibility = Visibility.Visible;

            _pageBannerWindow!.ShowToolRole(owns);
        }
        finally
        {
            _pageBannerApplying = false;
        }
    }

    private string PageBannerTabName()
    {
        var title = SelectedSheetTab()?.Title.Text;
        return string.IsNullOrWhiteSpace(title) ? "" : title;
    }
}
