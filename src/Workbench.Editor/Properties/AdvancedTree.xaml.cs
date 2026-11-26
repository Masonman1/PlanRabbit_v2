using System.Windows.Controls;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class AdvancedTree : UserControl
{
    public AdvancedTree()
    {
        InitializeComponent();
    }

    public void Reload(IReadOnlyList<PropertyKey> keys, IReadOnlyDictionary<string, AppCatalog.ScaffoldBag> bag)
    {
        _ = keys;
        _ = bag;
    }
}
