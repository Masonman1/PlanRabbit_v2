using System.Windows;
using System.Windows.Media;

namespace Workbench.Editor;

public partial class SheetView
{
    private Action<DrawingContext, Point>? _toolGhost;

    private Action? _toolCommit;

    private Point _toolGhostView;

    private void RegisterToolExtension(Action<DrawingContext, Point> ghost, Action commit)
    {
        _toolGhost = ghost;
        _toolCommit = commit;
    }

    private void MoveToolGhost(Point view)
    {
        if (_toolGhost is null)
            return;

        _toolGhostView = view;
        InvalidateLiveOverlay();
    }

    private void PaintToolGhost(DrawingContext drawingContext)
    {
        _toolGhost?.Invoke(drawingContext, _toolGhostView);
    }

    private bool CommitToolExtension()
    {
        if (_toolCommit is null)
            return false;

        _toolCommit();
        return true;
    }
}
