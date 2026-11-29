namespace Workbench.Editor;

public partial class SheetView
{
    private bool _recordInputHooked;

    protected override void OnContentChanged(object oldContent, object newContent)
    {
        base.OnContentChanged(oldContent, newContent);
        if (_recordInputHooked)
            return;

        _recordInputHooked = true;
        AttachArcInput();
        AttachBoxInput();
        AttachTypedInput();
        AttachFinishInput();
        AttachLastPointInput();
        AttachFreehandInput();
        AttachRecordMove();
    }
}
