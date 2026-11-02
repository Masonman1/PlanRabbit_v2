using System.Collections;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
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

    private Point? _sheetTabPress;

    private SheetTab? _sheetTabPressTab;

    private SheetTab? _sheetTabDrag;

    private bool _sheetTabMoving;

    private bool _sheetTabHold;

    private bool _sheetJobChanging;

    internal SheetView Sheet => SelectedSheetTab()?.View ?? SheetStandby();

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
        var folder = JobStore.IsOpen ? JobStore.OpenFolder ?? "" : "";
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
        MovePaste(leaving, tab.View);
        _highlightOpenedTab = true;
        if (!_openTabsRestoring)
            ScheduleOpenTabSave();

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
        MovePaste(leaving, arriving ?? SheetStandby());
        var tab = SelectedSheetTab();
        LastPage.SetShown(tab?.PageId ?? "");
        _pageTreePlace = tab?.Place ?? "";
        ApplyArrivingPageTree(SheetTabFrom(e.AddedItems) ?? tab);
        StampSheetPlaces();
        ReloadInstanceLists();
        SaveOpenTabs();
    }

    private void OnSheetTabPress(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || _sheetTabs is null)
            return;

        _sheetTabPress = null;
        _sheetTabPressTab = null;
        _sheetTabDrag = null;
        _sheetTabHold = false;
        if (IsSheetTabClose(e.OriginalSource as DependencyObject))
            return;

        var item = SheetTabItemFrom(e.OriginalSource as DependencyObject);
        if (item?.Tag is not SheetTab tab)
            return;

        _sheetTabPress = e.GetPosition(_sheetTabs);
        _sheetTabPressTab = tab;
    }

    private void OnSheetTabMove(object sender, MouseEventArgs e)
    {
        if (_sheetTabs is null || _sheetTabPress is null || _sheetTabPressTab is null)
            return;

        if (e.LeftButton != MouseButtonState.Pressed)
            return;

        var point = e.GetPosition(_sheetTabs);
        if (_sheetTabDrag is null)
        {
            var start = _sheetTabPress.Value;
            if (Math.Abs(point.X - start.X) < SystemParameters.MinimumHorizontalDragDistance)
                return;

            _sheetTabDrag = _sheetTabPressTab;
            if (!ReferenceEquals(_sheetTabs.SelectedItem, _sheetTabDrag.Item))
                _sheetTabs.SelectedItem = _sheetTabDrag.Item;

            _sheetTabHold = _sheetTabs.CaptureMouse();
        }

        var index = SheetTabDropIndex(point);
        if (index >= 0)
            MoveSheetTab(_sheetTabDrag, index);

        e.Handled = true;
    }

    private void OnSheetTabRelease(object sender, MouseButtonEventArgs e)
    {
        if (_sheetTabs is not null && _sheetTabDrag is not null)
        {
            var index = SheetTabDropIndex(e.GetPosition(_sheetTabs));
            if (index >= 0)
                MoveSheetTab(_sheetTabDrag, index);

            e.Handled = true;
        }

        EndSheetTabDrag();
    }

    private void OnSheetTabCaptureLost(object sender, MouseEventArgs e)
    {
        if (_sheetTabMoving)
            return;

        _sheetTabPress = null;
        _sheetTabPressTab = null;
        _sheetTabDrag = null;
        _sheetTabHold = false;
    }

    private void EndSheetTabDrag()
    {
        _sheetTabPress = null;
        _sheetTabPressTab = null;
        _sheetTabDrag = null;
        _sheetTabHold = false;
        if (_sheetTabs is not null && _sheetTabs.IsMouseCaptured)
            _sheetTabs.ReleaseMouseCapture();
    }

    private void MoveSheetTab(SheetTab tab, int index)
    {
        if (_sheetTabMoving || _sheetTabs is null)
            return;

        var from = _sheetTabsOpen.IndexOf(tab);
        if (from < 0 || index < 0 || index >= _sheetTabsOpen.Count || from == index)
            return;

        if (!ReferenceEquals(_sheetTabs.SelectedItem, tab.Item))
            _sheetTabs.SelectedItem = tab.Item;

        _sheetTabMoving = true;
        _sheetTabsAdjusting = true;
        try
        {
            _sheetTabsOpen.RemoveAt(from);
            _sheetTabsOpen.Insert(index, tab);
            _sheetTabs.Items.RemoveAt(from);
            _sheetTabs.Items.Insert(index, tab.Item);
            _sheetTabs.SelectedItem = tab.Item;
            _sheetTabs.UpdateLayout();
            if (_sheetTabHold && !_sheetTabs.IsMouseCaptured)
                _sheetTabHold = _sheetTabs.CaptureMouse();
        }
        finally
        {
            _sheetTabsAdjusting = false;
            _sheetTabMoving = false;
        }
    }

    // A header midpoint is the slot boundary, so the dragged tab does not trade places again while the pointer rests on it.
    private int SheetTabDropIndex(Point point)
    {
        var tabs = _sheetTabs;
        var dragged = _sheetTabDrag;
        if (tabs is null || dragged is null)
            return -1;

        var from = _sheetTabsOpen.IndexOf(dragged);
        if (from < 0)
            return -1;

        var target = from;
        var overHeader = false;
        for (var i = 0; i < _sheetTabsOpen.Count; i++)
        {
            var item = _sheetTabsOpen[i].Item;
            if (item.ActualWidth <= 0 || item.ActualHeight <= 0)
                continue;

            Point origin;
            try
            {
                origin = item.TranslatePoint(new Point(0, 0), tabs);
            }
            catch (InvalidOperationException)
            {
                continue;
            }

            if (point.Y >= origin.Y && point.Y <= origin.Y + item.ActualHeight)
                overHeader = true;

            var mid = origin.X + (item.ActualWidth / 2);
            if (point.X >= mid && i > target)
                target = i;
            else if (point.X <= mid && i < target)
                target = i;
        }

        return overHeader ? target : -1;
    }

    private static bool IsSheetTabClose(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is Button)
                return true;

            if (source is TabItem)
                return false;

            source = SheetTabParent(source);
        }

        return false;
    }

    private static TabItem? SheetTabItemFrom(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is TabItem item)
                return item;

            source = SheetTabParent(source);
        }

        return null;
    }

    private static DependencyObject? SheetTabParent(DependencyObject source)
    {
        if (source is Visual)
            return VisualTreeHelper.GetParent(source);

        return LogicalTreeHelper.GetParent(source);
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
            MovePaste(tab.View, SheetStandby());
            LastPage.SetShown("");
            _pageTreePlace = "";
        }
        else if (ReferenceEquals(active, tab))
        {
            var next = SelectedSheetTab();
            MovePaste(tab.View, next?.View ?? SheetStandby());
            LastPage.SetShown(next?.PageId ?? "");
            _pageTreePlace = next?.Place ?? "";
            // Remove suppresses SelectionChanged, so the tab that remains restores itself.
            ApplyArrivingPageTree(next);
        }
        else
        {
            MovePaste(tab.View, active?.View);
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
                LastPage.SetShown("");
                _pageTreePlace = "";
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
            MovePaste(tab.View, standby);

        if (!clearShown)
            return;

        LastPage.SetShown("");
        _pageTreePlace = "";
        StampSheetPlaces();
        ReloadInstanceLists();
        SaveOpenTabs();
    }

    private void DisarmSheets()
    {
        ArmedToolId = "";
        Draft = new Workbench.Domain.GeometryDraft();
        foreach (var tab in _sheetTabsOpen)
            DisarmSheet(tab.View);

        if (_sheetStandby is not null)
            DisarmSheet(_sheetStandby);
    }

    private static void DisarmSheet(SheetView view)
    {
        view.GeometryRecordCancel();
        // The new draft clears arc phase on the next bind.
        view.GeometryRecordArcKey();
    }

    internal void RenameSheetTab(string pageId, string? title, string? filePath)
    {
        if (string.IsNullOrEmpty(pageId))
            return;

        var text = SheetTabTitle(title);
        var place = FrameCache.Place(pageId, TiffPath(filePath)) ?? "";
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

        if (_highlightOpenedTab)
        {
            _highlightOpenedTab = false;
            MarkShownPage();
            return;
        }

        SyncShownHighlight();
    }

    private void StampSheet(SheetView view)
    {
        StampSheet(view, ShownPlace());
    }

    // OpenShownPage decodes when this place differs, so the stamp keeps each tab frame out of the LRU.
    private static void StampSheet(SheetView view, string? place)
    {
        WriteSheetField(view, "_openPlace", place);
    }

    private string? ShownPlace()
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

        return FrameCache.Place(pageId, TiffPath(filePath));
    }

    private static void MovePaste(SheetView? from, SheetView? to)
    {
        if (from is null || to is null || ReferenceEquals(from, to))
            return;

        if (ReadSheetField(from, "_paste") is not GeometryPaste paste || !paste.Armed)
            return;

        var pointer = ReadSheetField(from, "_pastePointer");
        WriteSheetField(from, "_paste", null);
        WriteSheetField(from, "_pastePointer", null);
        from.ShowPasteGhost();
        WriteSheetField(to, "_paste", paste);
        WriteSheetField(to, "_pastePointer", pointer);
        to.ShowPasteGhost();
    }

    private static object? ReadSheetField(SheetView view, string name)
    {
        return typeof(SheetView).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(view);
    }

    private static void WriteSheetField(SheetView view, string name, object? value)
    {
        typeof(SheetView).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(view, value);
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
