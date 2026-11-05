using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Workbench.Editor;

public partial class MainWindow
{
    private Border? _hotPageRow;

    private void PageTreePointerHover(object sender, MouseEventArgs e)
    {
        SetHotRow(RowAtHover(e.GetPosition(PageTree)));
    }

    private void SetHotRow(Border? row)
    {
        if (ReferenceEquals(_hotPageRow, row))
            return;

        var previous = _hotPageRow;
        _hotPageRow = row;
        if (previous is not null)
            PageTreeHover.SetIsHot(previous, false);

        if (row is not null)
            PageTreeHover.SetIsHot(row, true);

        if (previous is not null)
            ShowSlotButton(previous);

        if (row is not null)
            ShowSlotButton(row);
    }

    private Border? RowAtHover(Point point)
    {
        Border? found = null;
        var foundTop = double.NegativeInfinity;
        foreach (var row in _nodeSlotWatch)
        {
            if (!HoverContains(row, point, out var top))
                continue;

            if (found is not null && top < foundTop)
                continue;

            found = row;
            foundTop = top;
        }

        return found;
    }

    private bool HoverContains(Border row, Point point, out double top)
    {
        top = 0;
        if (!row.IsVisible || row.ActualHeight <= 0 || row.ActualWidth <= 0)
            return false;

        if (PresentationSource.FromVisual(row) is null)
            return false;

        var origin = row.TranslatePoint(new Point(0, 0), PageTree);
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
            var slotOrigin = slot.TranslatePoint(new Point(0, 0), PageTree);
            left = Math.Min(left, slotOrigin.X);
            right = Math.Max(right, slotOrigin.X + slot.ActualWidth);
        }

        return point.X >= left && point.X < right;
    }
}

public static class PageTreeHover
{
    public static readonly DependencyProperty IsHotProperty = DependencyProperty.RegisterAttached(
        "IsHot",
        typeof(bool),
        typeof(PageTreeHover),
        new FrameworkPropertyMetadata(false));

    public static bool GetIsHot(DependencyObject element)
    {
        return (bool)element.GetValue(IsHotProperty);
    }

    public static void SetIsHot(DependencyObject element, bool value)
    {
        element.SetValue(IsHotProperty, value);
    }
}
