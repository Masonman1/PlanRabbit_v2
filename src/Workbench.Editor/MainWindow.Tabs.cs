using System.Collections;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Workbench.Data;

namespace Workbench.Editor;

public partial class MainWindow
{
    private readonly List<SheetTab> _sheetTabsOpen = new();

    private TabControl? _sheetTabs;

    private SheetView? _sheetStandby;

    private string _sheetJobFolder = "";

    private bool _sheetTabsAdjusting;

    private bool _highlightOpenedTab;

    private bool _sheetTabHooked;

    private bool _sheetJobChanging;

    internal SheetView Sheet => PageBannerSheet() ?? SelectedSheetTab()?.View ?? SheetStandby();

    private void EnsureSheetTabHook()
    {
        if (_sheetTabHooked)
            return;

        _sheetTabHooked = true;
        Activated += (_, _) => StampSheetPlaces();
        Closing += (_, _) => SaveOpenTabs();
    }

    private void SyncSheetJob()
    {
        if (_sheetStandby is not null)
            _sheetStandby._folder = _openFolder;

        var folder = _openFolder;
        if (string.Equals(folder, _sheetJobFolder, StringComparison.OrdinalIgnoreCase))
            return;

        _sheetJobFolder = folder;
        _sheetJobChanging = true;
        try
        {
            CloseAllSheetTabs(false);
        }
        finally
        {
            _sheetJobChanging = false;
        }
    }

    private TabControl SheetTabs()
    {
        if (_sheetTabs is not null)
            return _sheetTabs;

        _sheetTabs = new TabControl
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch
        };
        _sheetTabs.SelectionChanged += OnSheetTabsChanged;
        _sheetTabs.PreviewMouseLeftButtonDown += OnSheetTabPress;
        _sheetTabs.PreviewMouseMove += OnSheetTabMove;
        _sheetTabs.PreviewMouseLeftButtonUp += OnSheetTabRelease;
        _sheetTabs.LostMouseCapture += OnSheetTabCaptureLost;
        return _sheetTabs;
    }

    private void EnterSheetMode()
    {
        if (SheetHost is null)
            return;

        var tabs = SheetTabs();
        if (!ReferenceEquals(SheetHost.Content, tabs))
            SheetHost.Content = tabs;
    }

    private void LeaveSheetMode()
    {
        if (SheetHost is not null)
            SheetHost.Content = null;
    }

    private SheetTab? SelectedSheetTab()
    {
        if (_sheetTabs?.SelectedItem is not TabItem item)
            return null;

        return item.Tag as SheetTab;
    }

    internal string ShownTabPageId()
    {
        return SelectedSheetTab()?.PageId ?? "";
    }

    private SheetView SheetStandby()
    {
        if (_sheetStandby is not null)
            return _sheetStandby;

        _sheetStandby = CreateSheetView();
        return _sheetStandby;
    }

    private SheetView CreateSheetView()
    {
        var view = new SheetView
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch
        };
        view._folder = _openFolder;
        view.ApplyTemplate();
        StampSheet(view);
        return view;
    }

    private SheetTab CreateSheetTab()
    {
        var view = CreateSheetView();
        var title = new TextBlock
        {
            Text = "empty",
            VerticalAlignment = VerticalAlignment.Center
        };
        var close = new Button
        {
            Content = "×",
            Margin = new Thickness(8, 0, 0, 0),
            Padding = new Thickness(6, 0, 6, 0),
            Focusable = false,
            VerticalAlignment = VerticalAlignment.Center
        };
        var header = new StackPanel
        {
            Orientation = Orientation.Horizontal
        };
        header.Children.Add(title);
        header.Children.Add(close);
        var item = new TabItem
        {
            Header = header,
            Content = view
        };
        var tab = new SheetTab(view, item, title);
        item.Tag = tab;
        close.Click += (_, _) => CloseSheetTab(tab);
        return tab;
    }

    private SheetTab AddEmptyTab()
    {
        EnsureSheetTabHook();
        // SelectionChanged is suppressed while the new tab is selected.
        if (!_openTabsRestoring)
            RememberPageTree(SelectedSheetTab());
        var leaving = SelectedSheetTab()?.View ?? _sheetStandby;
        DisarmSheets();
        var tab = CreateSheetTab();
        _sheetTabsOpen.Add(tab);
        _sheetTabsAdjusting = true;
        var tabs = SheetTabs();
        tabs.Items.Add(tab.Item);
        tabs.SelectedItem = tab.Item;
        EnterSheetMode();
        _sheetTabsAdjusting = false;
        MovePaste(leaving, tab.View, tab.PageId);
        _highlightOpenedTab = true;
        if (!_openTabsRestoring)
            ScheduleOpenTabSave();

        ApplyPageBanner();
        return tab;
    }

    private void OnSheetTabsChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_sheetTabsAdjusting || _openTabsRestoring || !ReferenceEquals(e.Source, _sheetTabs))
            return;

        RememberPageTree(SheetTabFrom(e.RemovedItems));
        DisarmSheets();
        var leaving = SheetFrom(e.RemovedItems);
        var arriving = SheetFrom(e.AddedItems) ?? SelectedSheetTab()?.View;
        var tab = SelectedSheetTab();
        MovePaste(leaving, arriving ?? SheetStandby(), (SheetTabFrom(e.AddedItems) ?? tab)?.PageId ?? "");
        ApplyArrivingPageTree(SheetTabFrom(e.AddedItems) ?? tab);
        StampSheetPlaces();
        ReloadInstanceLists();
        SaveOpenTabs();
    }

    private static SheetView? SheetFrom(IList items)
    {
        if (items.Count == 0 || items[0] is not TabItem item)
            return null;

        return item.Tag is SheetTab tab ? tab.View : item.Content as SheetView;
    }

    private static SheetTab? SheetTabFrom(IList items)
    {
        if (items.Count == 0 || items[0] is not TabItem item)
            return null;

        return item.Tag as SheetTab;
    }

    private void CloseSheetTab(SheetTab tab)
    {
        if (!_sheetTabsOpen.Contains(tab))
            return;

        var active = SelectedSheetTab();
        DisarmSheets();
        ReleaseSheetFrame(tab);
        _sheetTabsOpen.Remove(tab);
        _sheetTabsAdjusting = true;
        tab.Item.Content = null;
        _sheetTabs?.Items.Remove(tab.Item);
        _sheetTabsAdjusting = false;
        if (_sheetTabsOpen.Count == 0)
        {
            LeaveSheetMode();
            MovePaste(tab.View, SheetStandby(), "");
        }
        else if (ReferenceEquals(active, tab))
        {
            var next = SelectedSheetTab();
            MovePaste(tab.View, next?.View ?? SheetStandby(), next?.PageId ?? "");
            // Remove suppresses SelectionChanged, so the tab that remains restores itself.
            ApplyArrivingPageTree(next);
        }
        else
        {
            MovePaste(tab.View, active?.View, active?.PageId ?? "");
        }

        StampSheetPlaces();
        ReloadInstanceLists();
        SaveOpenTabs();
    }

    private void CloseAllSheetTabs(bool clearShown)
    {
        if (_sheetTabsOpen.Count == 0)
        {
            LeaveSheetMode();
            if (clearShown)
            {
                StampSheetPlaces();
                SaveOpenTabs();
            }

            return;
        }

        DisarmSheets();
        var holders = _sheetTabsOpen.ToList();
        var standby = SheetStandby();
        _sheetTabsAdjusting = true;
        foreach (var tab in holders)
        {
            ReleaseSheetFrame(tab);
            _sheetTabs?.Items.Remove(tab.Item);
            tab.Item.Content = null;
        }

        _sheetTabsOpen.Clear();
        _sheetTabsAdjusting = false;
        LeaveSheetMode();
        foreach (var tab in holders)
            MovePaste(tab.View, standby, "");

        if (!clearShown)
        {
            ApplyPageBanner();
            return;
        }

        StampSheetPlaces();
        ReloadInstanceLists();
        SaveOpenTabs();
    }

    internal void ClearSheetHolds()
    {
        foreach (var tab in _sheetTabsOpen)
            ClearSheetHold(tab.View);

        if (_sheetStandby is not null)
            ClearSheetHold(_sheetStandby);
    }

    private static void ClearSheetHold(SheetView view)
    {
        view.AbandonHeldDraft();
        view.GeometrySelectClear(false, false);
    }

    private void DisarmSheets()
    {
        foreach (var tab in _sheetTabsOpen)
            DisarmSheet(tab.View);

        if (_sheetStandby is not null)
            DisarmSheet(_sheetStandby);
    }

    private static void DisarmSheet(SheetView view)
    {
        view.AbandonHeldDraft();
        view.ClearGuidelines();
        view.EndCalibrate();
        view.CancelLevel();
        view.CancelOverlayScale();
    }

    internal void RenameSheetTab(string pageId, string? title, string? filePath)
    {
        if (string.IsNullOrEmpty(pageId))
            return;

        var text = SheetTabTitle(title);
        var folder = _openFolder;
        var place = SheetPlace(pageId, JobStore.JobFileFor(folder, filePath)) ?? "";
        foreach (var tab in _sheetTabsOpen)
        {
            if (tab.PageId != pageId)
                continue;

            tab.Title.Text = text;
            if (place.Length > 0)
                tab.Place = place;
        }

        StampSheetPlaces();
    }

    private static string SheetTabTitle(string? name)
    {
        return string.IsNullOrWhiteSpace(name) ? "empty" : name;
    }

    private void StampSheetPlaces()
    {
        var place = ShownPlace();
        foreach (var tab in _sheetTabsOpen)
            StampSheet(tab.View, place);

        if (_sheetStandby is not null)
            StampSheet(_sheetStandby, place);

        ApplyPageBanner();
        if (_highlightOpenedTab)
        {
            _highlightOpenedTab = false;
            MarkShownPage();
            return;
        }

        SyncShownHighlight(ShownTabPageId());
    }

    private void StampSheet(SheetView view)
    {
        StampSheet(view, ShownPlace());
    }

    // OpenShownPage unpacks when this place differs, so the stamp leaves the shown pixels in place.
    private static void StampSheet(SheetView view, string? place)
    {
        WriteSheetField(view, "_openPlace", place);
    }

    internal static string? SheetPlace(string? pageId, string? tiffPath)
    {
        if (string.IsNullOrEmpty(pageId) || string.IsNullOrWhiteSpace(tiffPath))
            return null;

        var path = tiffPath.Trim();
        try
        {
            if (Path.IsPathRooted(path))
                path = Path.GetFullPath(path);
        }
        catch (Exception error) when (error is ArgumentException
            or NotSupportedException
            or PathTooLongException
            or IOException)
        {
            return null;
        }

        return pageId + "\n" + path;
    }

    private string? ShownPlace()
    {
        var folder = _openFolder;
        var pageId = LastPage.ShownPage(ShownTabPageId());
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

        return SheetPlace(pageId, JobStore.JobFileFor(folder, filePath));
    }

    private sealed partial class SheetTab
    {
        public SheetTab(SheetView view, TabItem item, TextBlock title)
        {
            View = view;
            Item = item;
            Title = title;
        }

        public SheetView View { get; }

        public TabItem Item { get; }

        public TextBlock Title { get; }

        public string PageId { get; set; } = "";

        public string Place { get; set; } = "";

        public BitmapSource? Frame { get; set; }
    }
}
