using System.Windows.Input;

namespace Workbench.Editor;

public partial class SheetView
{
    public void GeometryPasteCancel()
    {
        if (_paste is not { Armed: true })
            return;

        _paste.Drop();
        ShowPasteGhost();
    }

    private void OnPasteCancelKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || _paste is not { Armed: true })
            return;

        GeometryPasteCancel();
    }
}
