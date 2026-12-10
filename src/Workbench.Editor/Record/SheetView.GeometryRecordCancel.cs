using Workbench.Domain;

namespace Workbench.Editor;

public partial class SheetView
{
    public void GeometryRecordCancel()
    {
        _gestureSource = GestureSource.CancelCall;
        Dispatch(GeometryGestureKind.Cancel, ReadFacts());
    }

    public void AbandonHeldDraft()
    {
        var draft = CurrentDraft();
        if (!draft.Open && draft.InstanceId.Length == 0)
            return;

        GeometryRecordCancel();
    }
}
