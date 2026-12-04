using System.Windows.Input;

namespace Workbench.Editor;

public partial class MainWindow
{
    private bool _disarmHooked;

    public void ToolDisarm()
    {
        ClearNextFinish(Sheet.RecordInstanceId);
        if (!ToolIsArmed())
            return;

        ArmedToolId = "";
        Sheet.GeometryRecordCancel();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        if (_disarmHooked)
            return;

        _disarmHooked = true;
        PreviewKeyDown += OnToolDisarmKey;
    }

    private void OnToolDisarmKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || e.Handled)
            return;

        ClearNextFinish(Sheet.RecordInstanceId);
        if (ToolIsArmed())
            ToolDisarm();

        Sheet.GeometrySelectClear(false, false);
        Sheet.GeometrySelectWindowClear();
        Sheet.CancelVertexDrag();
    }

    private bool ToolIsArmed()
    {
        if (!string.IsNullOrEmpty(ArmedToolId))
            return true;

        return !string.IsNullOrEmpty(Sheet.ArmedToolId);
    }
}
