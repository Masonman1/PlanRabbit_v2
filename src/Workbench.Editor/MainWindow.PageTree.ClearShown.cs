namespace Workbench.Editor;

public partial class MainWindow
{
    internal void ClearShownPage()
    {
        CloseAllSheetTabs(true);
        Sheet.DropPageFiles();
    }
}
