using Workbench.Domain;

namespace Workbench.Editor;

public partial class InstanceSheet
{
    public void Save(GeometryInstance instance)
    {
        foreach (var row in Rows)
            instance.Bag.Values[row.Key] = row.Value;
    }
}
