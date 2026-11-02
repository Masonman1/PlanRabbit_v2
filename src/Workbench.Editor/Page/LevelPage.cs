using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    private bool _levelInputHooked;

    private void LevelClick(object sender, RoutedEventArgs e)
    {
        if (!RotateReady())
            return;

        EnsureLevelInput();
        var tab = SelectedSheetTab();
        if (tab is null || string.IsNullOrEmpty(tab.PageId))
            return;

        foreach (var open in _sheetTabsOpen)
            open.View.CancelLevel();

        tab.View.BeginLevel(tab.PageId);
    }

    internal void ShowStoredLevel(string pageId, double levelDegrees)
    {
        foreach (var open in _sheetTabsOpen)
        {
            if (open.PageId == pageId)
                open.View.ShowPageLevel(levelDegrees);
        }
    }

    private void EnsureLevelInput()
    {
        if (_levelInputHooked)
            return;

        _levelInputHooked = true;
        PreviewKeyDown += OnLevelCancelKey;
        AddHandler(PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler(OnLevelPointerDown), true);
    }

    private void OnLevelCancelKey(object sender, KeyEventArgs e)
    {
        if (e.Handled || e.Key != Key.Escape)
            return;

        var armed = false;
        foreach (var open in _sheetTabsOpen)
        {
            if (!open.View.Leveling)
                continue;

            open.View.CancelLevel();
            armed = true;
        }

        if (!armed)
            return;

        e.Handled = true;
    }

    private void OnLevelPointerDown(object sender, MouseButtonEventArgs e)
    {
        if (e.Handled || e.ChangedButton != MouseButton.Left)
            return;

        var tab = SelectedSheetTab();
        if (tab is null || !tab.View.Leveling)
            return;

        if (e.OriginalSource is not DependencyObject source || !IsLevelSheet(tab.View, source))
            return;

        tab.View.AcceptLevelPoint(e.GetPosition(tab.View));
        e.Handled = true;
    }

    private static bool IsLevelSheet(SheetView sheet, DependencyObject source)
    {
        DependencyObject? node = source;
        while (node is not null)
        {
            if (ReferenceEquals(node, sheet))
                return true;

            DependencyObject? next = null;
            if (node is Visual)
                next = VisualTreeHelper.GetParent(node);

            if (next is null)
                next = LogicalTreeHelper.GetParent(node);

            node = next;
        }

        return false;
    }
}

public partial class SheetView
{
    private bool _leveling;

    private string _levelPageId = "";

    private GeometryPoint? _levelStart;

    private Line? _levelLine;

    public bool Leveling => _leveling;

    public void BeginLevel(string pageId)
    {
        CancelLevel();
        if (string.IsNullOrEmpty(pageId))
            return;

        _levelPageId = pageId;
        _levelStart = null;
        _leveling = true;
        PreviewMouseMove += OnLevelMove;
        Cursor = Cursors.Cross;
    }

    public void CancelLevel()
    {
        if (_leveling)
        {
            _leveling = false;
            PreviewMouseMove -= OnLevelMove;
            Cursor = null;
        }

        _levelStart = null;
        _levelPageId = "";
        if (_levelLine is null)
            return;

        SheetCanvas?.Children.Remove(_levelLine);
        _levelLine = null;
    }

    internal void AcceptLevelPoint(Point viewPoint)
    {
        if (!_leveling)
            return;

        var page = ViewToPage(viewPoint);
        if (_levelStart is null)
        {
            _levelStart = page;
            ShowLevelLine(page, page);
            return;
        }

        // Ortho does not lock this line. The end is the freehand point.
        var start = _levelStart.Value;
        if (!TryLevelDegrees(start, page, _rotation, out var degrees))
            return;

        CommitLevel(degrees);
    }

    private void OnLevelMove(object sender, MouseEventArgs e)
    {
        if (!_leveling || _levelStart is null)
            return;

        var page = ViewToPage(e.GetPosition(this));
        ShowLevelLine(_levelStart.Value, page);
    }

    private void CommitLevel(double degrees)
    {
        var pageId = _levelPageId;
        CancelLevel();
        if (pageId.Length == 0)
            return;

        double stored;
        try
        {
            stored = new PageStore().Level(pageId, degrees);
        }
        catch (Exception error)
        {
            MessageBox.Show(HostWindow(), error.Message, "Level", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var window = HostWindow();
        if (window is null)
        {
            ShowPageLevel(stored);
            return;
        }

        window.ShowStoredLevel(pageId, stored);
    }

    private void ShowLevelLine(GeometryPoint start, GeometryPoint end)
    {
        if (SheetCanvas is null)
            return;

        if (_levelLine is null)
        {
            _levelLine = new Line
            {
                Stroke = Brushes.Black,
                IsHitTestVisible = false
            };
            Panel.SetZIndex(_levelLine, 1);
            SheetCanvas.Children.Add(_levelLine);
        }

        var scale = _view.Scale > 0 && double.IsFinite(_view.Scale) ? _view.Scale : 1;
        _levelLine.StrokeThickness = 1 / scale;
        _levelLine.X1 = start.X;
        _levelLine.Y1 = start.Y;
        _levelLine.X2 = end.X;
        _levelLine.Y2 = end.Y;
        _levelLine.Visibility = Visibility.Visible;
        if (_pageImage?.RenderTransform is Transform transform)
            _levelLine.RenderTransform = transform;
    }

    private void StickLevelLine()
    {
        if (_levelLine is null || _levelStart is null)
            return;

        ShowLevelLine(_levelStart.Value, new GeometryPoint(_levelLine.X2, _levelLine.Y2));
    }

    // Page.LevelDegrees makes this page-space line horizontal after the quarter-turn.
    private static bool TryLevelDegrees(GeometryPoint start, GeometryPoint end, int rotation, out double degrees)
    {
        degrees = 0;
        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        if (!double.IsFinite(dx) || !double.IsFinite(dy) || (dx == 0 && dy == 0))
            return false;

        var pageDegrees = Math.Atan2(dy, dx) * 180.0 / Math.PI;
        degrees = NearestHorizontal(-pageDegrees - Quarter(rotation));
        return double.IsFinite(degrees);
    }

    private static double NearestHorizontal(double degrees)
    {
        var turns = degrees % 360.0;
        if (turns > 180.0)
            turns -= 360.0;
        else if (turns <= -180.0)
            turns += 360.0;

        if (turns > 90.0)
            turns -= 180.0;
        else if (turns < -90.0)
            turns += 180.0;

        return turns;
    }
}
