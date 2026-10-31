using System.Windows.Input;

namespace Workbench.Editor;

public partial class SheetView
{
    private bool _pasteCtrlDown;

    private bool _pasteCtrlChord;

    public void GeometryPasteCorner()
    {
        if (_paste is not { Armed: true })
            return;

        _paste.CycleCorner();
        ShowPasteGhost();
    }

    private void OnPasteCornerDown(object sender, KeyEventArgs e)
    {
        if (!IsPasteCtrl(e.Key))
        {
            if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
                _pasteCtrlChord = true;

            return;
        }

        if (e.IsRepeat)
            return;

        _pasteCtrlDown = true;
        _pasteCtrlChord = false;
    }

    private void OnPasteCornerUp(object sender, KeyEventArgs e)
    {
        if (!IsPasteCtrl(e.Key))
            return;

        var cycle = _pasteCtrlDown && !_pasteCtrlChord;
        _pasteCtrlDown = false;
        _pasteCtrlChord = false;
        if (!cycle)
            return;

        GeometryPasteCorner();
    }

    private static bool IsPasteCtrl(Key key)
    {
        return key == Key.LeftCtrl || key == Key.RightCtrl;
    }
}
