using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Workbench.Data;

namespace Workbench.Editor;

public partial class SheetView
{
    private const double OverlayCardGap = 16;

    private Border? _overlayCard;

    private TextBlock? _overlayText;

    private void ShowOverlayCard(Point view)
    {
        if (Content is not Grid grid)
            return;

        if (_overlayCard is null)
        {
            _overlayText = new TextBlock
            {
                Foreground = Brushes.Black,
                VerticalAlignment = VerticalAlignment.Top,
                IsHitTestVisible = false
            };
            _overlayCard = new Border
            {
                Background = Brushes.White,
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(4),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed,
                Child = _overlayText
            };
            Panel.SetZIndex(_overlayCard, 5);
            grid.Children.Add(_overlayCard);
        }

        if (_overlayText is null)
            return;

        _overlayText.Text = OverlayCardText();
        _overlayCard.Visibility = Visibility.Visible;
        _overlayCard.Margin = OverlayCardOffset(view);
    }

    private static Thickness OverlayCardOffset(Point view)
    {
        return new Thickness(view.X + OverlayCardGap, view.Y + OverlayCardGap, 0, 0);
    }

    private string OverlayCardText()
    {
        if (string.Equals(_overlayMode, PageOverlay.StretchMode, StringComparison.Ordinal))
            return OverlayStretchCardText();

        if (string.Equals(_overlayMode, PageOverlay.MoveMode, StringComparison.Ordinal))
        {
            return _overlayStep == 0
                ? "Click a point on the overlay"
                : "Click again to lock";
        }

        if (string.Equals(_overlayMode, PageOverlay.AlignMode, StringComparison.Ordinal))
        {
            return _overlayStep switch
            {
                0 => "Click a point on the overlay",
                1 => "Click where that point belongs",
                2 => "Click a second point on the overlay",
                _ => "Click to lock"
            };
        }

        return _overlayStep switch
        {
            0 => "Click a point on the overlay",
            1 => "Click the sheet where that point belongs",
            2 => "Click a second point on the overlay",
            _ => "Click where that second point belongs"
        };
    }

    private string OverlayStretchCardText()
    {
        return _overlayStep switch
        {
            0 => "Click the line on the overlay. First point.",
            1 => "Click the line on the overlay. Second point.",
            2 => "Click the matching line on the sheet. First point.",
            3 => "Click the matching line on the sheet. Second point.",
            4 => "Click a point on the overlay to pin.",
            5 => "Click where that point belongs.",
            6 => "Click a second point on the overlay.",
            _ => "Click where that point belongs."
        };
    }
}
