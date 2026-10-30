using System.Windows.Input;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    private bool _disarmHooked;

    public void ToolDisarm()
    {
        if (!ToolIsArmed())
            return;

        ArmedToolId = "";
        Draft = new GeometryDraft();
        Sheet.GeometryRecordCancel();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        if (_disarmHooked)
            return;

        _disarmHooked = true;
        PreviewKeyDown += OnToolDisarmKey;
        EnsureLinearButton();
    }

    private void OnToolDisarmKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || e.Handled || !ToolIsArmed())
            return;

        ToolDisarm();
        e.Handled = true;
    }

    private bool ToolIsArmed()
    {
        if (!string.IsNullOrEmpty(ArmedToolId))
            return true;

        return !string.IsNullOrEmpty(Sheet.ArmedToolId);
    }
}
