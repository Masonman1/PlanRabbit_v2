using System.Windows;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public void GeometryRecordMove(double x, double y, double viewX, double viewY)
    {
        GeometryGuide(x, y, Environment.TickCount64);
        if (_circleClosed || DraftKind == BoxKind || DraftPoints.Count < 1)
        {
            ClearRubber();
            return;
        }

        SetRubber(SnapWinner(x, y), viewX, viewY);
    }

    private void AttachRecordMove()
    {
        EnsureModeMove();
    }

    private void ApplyRecordPointer(Point view)
    {
        if (_gesture is not null)
        {
            var page = ToPage(view);
            GeometryRecordMove(page.X, page.Y, view.X, view.Y);
            BeginLiveOverlay();
            InvalidateOverlay();
            return;
        }

        _gestureView = view;
        _gestureSource = GestureSource.Pointer;
        Dispatch(GeometryGestureKind.Pointer, ReadFacts());
    }
}
