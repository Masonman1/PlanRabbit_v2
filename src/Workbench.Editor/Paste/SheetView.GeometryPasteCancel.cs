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
}
