using System.Windows;
using System.Windows.Input;

namespace Workbench.Editor;

public partial class MainWindow
{
    private void LinearButton_Click(object sender, RoutedEventArgs e)
    {
        ToolArm();
        // Record, snap, and guide read the sheet tool. ToolArm writes the window tool.
        Sheet.MirrorArmedTool(ArmedToolId);
    }

    private void SnapCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        Sheet.VertexSnap = SnapCheckBox.IsChecked == true;
    }

    private void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
            return;

        Sheet.GeometryRecordCancel();
        Sheet.InvalidateTestView();
        e.Handled = true;
    }
}
