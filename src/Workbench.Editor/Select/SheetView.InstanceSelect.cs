namespace Workbench.Editor;

public partial class SheetView
{
    public void SelectInstanceSections(string instanceId)
    {
        Selection.Clear();
        if (instanceId.Length > 0)
        {
            foreach (var section in Sections)
            {
                if (string.Equals(section.InstanceId, instanceId, StringComparison.Ordinal))
                    Selection.Add(section);
            }
        }

        InvalidateOverlay();
    }
}
