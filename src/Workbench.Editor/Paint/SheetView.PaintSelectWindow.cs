using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Workbench.Editor;

public partial class SheetView
{
    private void PaintSelectWindow(DrawingContext drawingContext)
    {
        if (!_selectWindowDown || ArmedToolId.Length > 0)
            return;

        var page = ViewToPage(Mouse.GetPosition(this));
        if (!double.IsFinite(page.X) || !double.IsFinite(page.Y))
            return;

        if (!double.IsFinite(_selectWindowX) || !double.IsFinite(_selectWindowY))
            return;

        if (DragViewPixels(_selectWindowX, _selectWindowY, page.X, page.Y) <= VertexDragSlop)
            return;

        var fill = new SolidColorBrush(SystemColors.HighlightColor) { Opacity = 0.35 };
        fill.Freeze();
        var pen = new Pen(Brushes.Black, 1);
        pen.Freeze();
        drawingContext.DrawRectangle(
            fill,
            pen,
            RectFromCorners(_selectWindowX, _selectWindowY, page.X, page.Y));
    }
}
