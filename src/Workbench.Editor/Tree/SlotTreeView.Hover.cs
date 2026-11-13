using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Workbench.Editor;

public partial class SlotTreeView
{
    public static readonly DependencyProperty IsHotProperty = DependencyProperty.RegisterAttached(
        "IsHot",
        typeof(bool),
        typeof(SlotTreeView),
        new FrameworkPropertyMetadata(false));

    public static readonly DependencyProperty ShowOnHoverProperty = DependencyProperty.RegisterAttached(
        "ShowOnHover",
        typeof(bool),
        typeof(SlotTreeView),
        new FrameworkPropertyMetadata(false));

    private readonly HashSet<Border> _rows = new();

    private Border? _hot;

    public static void SetIsHot(DependencyObject element, bool value)
    {
        element.SetValue(IsHotProperty, value);
    }

    public static bool GetShowOnHover(DependencyObject element)
    {
        return (bool)element.GetValue(ShowOnHoverProperty);
    }

    public static void SetShowOnHover(DependencyObject element, bool value)
    {
        element.SetValue(ShowOnHoverProperty, value);
    }

    private void TreeHover(object sender, MouseEventArgs e)
    {
        if (e.RoutedEvent == Mouse.MouseLeaveEvent)
        {
            SetHot(null);
            return;
        }

        SetHot(RowAt(e.GetPosition(this)));
    }

    private void SetHot(Border? row)
    {
        if (ReferenceEquals(_hot, row))
            return;

        var previous = _hot;
        _hot = row;
        ApplyHot(previous, false);
        ApplyHot(row, true);
    }

    private void ApplyHot(Border? row, bool hot)
    {
        if (row is null)
            return;

        SetIsHot(row, hot);
        var slot = NamedChild<Canvas>(row, "NodeSlot");
        if (slot is null)
            return;

        var hover = false;
        foreach (UIElement child in slot.Children)
        {
            if (!GetShowOnHover(child))
                continue;

            hover = true;
            child.Visibility = hot ? Visibility.Visible : Visibility.Collapsed;
        }

        if (!hover)
            return;

        if (hot)
            AlignRow(row);

        slot.IsHitTestVisible = hot;
    }

    private Border? RowAt(Point point)
    {
        Border? found = null;
        var foundTop = double.NegativeInfinity;
        foreach (var row in _rows)
        {
            if (!RowContains(row, point, out var top))
                continue;

            if (found is not null && top < foundTop)
                continue;

            found = row;
            foundTop = top;
        }

        return found;
    }

    private bool RowContains(Border row, Point point, out double top)
    {
        top = 0;
        if (!row.IsVisible || row.ActualHeight <= 0 || row.ActualWidth <= 0)
            return false;

        if (PresentationSource.FromVisual(row) is null)
            return false;

        var origin = row.TranslatePoint(new Point(0, 0), this);
        top = origin.Y;
        var bottom = top + row.ActualHeight;
        if (point.Y < top || point.Y >= bottom)
            return false;

        var left = origin.X;
        var right = origin.X + row.ActualWidth;
        var slot = NamedChild<Canvas>(row, "NodeSlot");
        if (slot is not null
            && slot.Tag is double
            && slot.ActualWidth > 0
            && slot.ActualHeight > 0
            && PresentationSource.FromVisual(slot) is not null)
        {
            var slotOrigin = slot.TranslatePoint(new Point(0, 0), this);
            left = Math.Min(left, slotOrigin.X);
            right = Math.Max(right, slotOrigin.X + slot.ActualWidth);
        }

        return point.X >= left && point.X < right;
    }

    private bool TrackRow(Border row)
    {
        return _rows.Add(row);
    }

    private void ReleaseRow(Border row)
    {
        _rows.Remove(row);
        if (!ReferenceEquals(_hot, row))
            return;

        SetIsHot(row, false);
        _hot = null;
    }
}
