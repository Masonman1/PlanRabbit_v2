using System.Windows.Input;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    private bool _disarmHooked;

    public void ToolDisarm()
    {
        ClearNextFinish();
        if (!ToolIsArmed())
            return;

        ArmedToolId = "";
        Draft = new GeometryDraft();
        Sheet.GeometryRecordCancel();
        Sheet.GeometrySelectClear(false, false);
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

        ClearNextFinish();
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
