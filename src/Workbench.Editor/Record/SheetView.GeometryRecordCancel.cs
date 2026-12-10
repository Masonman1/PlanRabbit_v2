using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public void GeometryRecordCancel()
    {
        _gestureSource = GestureSource.CancelCall;
        Dispatch(GeometryGestureKind.Cancel, ReadFacts());
    }
}
