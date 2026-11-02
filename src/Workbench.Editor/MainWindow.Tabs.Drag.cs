using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Workbench.Editor;

public partial class MainWindow
{
    private Point? _sheetTabPress;

    private SheetTab? _sheetTabPressTab;

    private SheetTab? _sheetTabDrag;

    private bool _sheetTabMoving;

    private bool _sheetTabHold;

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
}
