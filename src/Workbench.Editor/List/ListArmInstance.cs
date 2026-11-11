using System.Windows.Controls;
using System.Windows.Input;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class MainWindow
{
    public GeometryInstance? NextFinish { get; private set; }

    private void AttachListArm(ListBox list)
    {
        list.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (e.ChangedButton != MouseButton.Left)
                return;

            var instance = ListRowFormat.InstanceOf(ListRowFormat.RowItem(e.OriginalSource));
            if (instance is null)
                return;

            ListArmInstance(instance);
        };
    }

    public void ListArmInstance(GeometryInstance instance)
    {
        // Does not change the page.
        if (instance is null)
            return;

        if (ArmedToolId != LinearToolId && Sheet.ArmedToolId != LinearToolId)
            return;

        NextFinish = instance;
    }

    private void ClearNextFinish()
    {
        // Sheet teardown clears the window tool before this runs, and that drop writes nothing.
        if (ArmedToolId.Length > 0)
            Sheet.CommitPlacedPoints();

        NextFinish = null;
    }
}
