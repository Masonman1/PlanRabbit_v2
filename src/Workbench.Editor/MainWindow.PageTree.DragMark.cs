using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Workbench.Editor;

public partial class MainWindow
{
    private PageTreeDragAdorner? _pageTreeMark;

    private void ShowDragMark(PageDrop drop)
    {
        var layer = AdornerLayer.GetAdornerLayer(PageTree);
        if (layer is null)
            return;

        if (_pageTreeMark is null)
        {
            _pageTreeMark = new PageTreeDragAdorner(PageTree);
            layer.Add(_pageTreeMark);
        }

        if (drop.IntoFolder && drop.Row is not null)
        {
            var origin = drop.Row.TranslatePoint(new Point(0, 0), PageTree);
            var row = RowHeight(drop.Row);
            var levelX = ChildLevelX(drop.Row);
            _pageTreeMark.Show(
                new Rect(origin.X, origin.Y, drop.Row.ActualWidth, row),
                levelX,
                origin.Y + row,
                PageTree.ActualWidth - 2);
            return;
        }

        _pageTreeMark.Show(null, drop.MarkX, drop.MarkY, PageTree.ActualWidth - 2);
    }

    private double ChildLevelX(TreeViewItem item)
    {
        if (item.Items.Count > 0
            && item.ItemContainerGenerator.ContainerFromIndex(0) is TreeViewItem child)
            return child.TranslatePoint(new Point(0, 0), PageTree).X;

        var header = HeaderOf(item);
        if (header is not null)
            return header.TranslatePoint(new Point(0, 0), PageTree).X;

        return item.TranslatePoint(new Point(0, 0), PageTree).X;
    }

    private void ClearDragMark()
    {
        if (_pageTreeMark is null)
            return;

        var layer = AdornerLayer.GetAdornerLayer(PageTree);
        layer?.Remove(_pageTreeMark);
        _pageTreeMark = null;
    }

    private sealed class PageTreeDragAdorner : Adorner
    {
        private Rect _highlight;

        private bool _showHighlight;

        private double _markX;

        private double _markY;

        private double _markRight;

        private bool _showMark;

        public PageTreeDragAdorner(UIElement adorned)
            : base(adorned)
        {
            IsHitTestVisible = false;
        }

        public void Show(Rect? folder, double x, double y, double right)
        {
            _showHighlight = folder is Rect;
            if (folder is Rect rect)
                _highlight = rect;

            _showMark = true;
            _markX = x;
            _markY = y;
            _markRight = right;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext context)
        {
            var brush = SystemColors.HighlightBrush;
            if (_showHighlight && _highlight.Width > 0 && _highlight.Height > 0)
            {
                var fill = new SolidColorBrush(SystemColors.HighlightColor) { Opacity = 0.35 };
                context.DrawRectangle(fill, new Pen(brush, 1), _highlight);
            }

            if (!_showMark)
                return;

            var pen = new Pen(brush, 2);
            var x = Math.Max(0, _markX);
            var right = Math.Max(x + 16, _markRight);
            context.DrawLine(pen, new Point(x, _markY), new Point(right, _markY));
            context.DrawLine(pen, new Point(x, _markY - 4), new Point(x, _markY + 4));
        }
    }
}
