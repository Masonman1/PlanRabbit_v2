using System.Windows.Controls;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class AdvancedView : UserControl
{
    public AdvancedView()
    {
        InitializeComponent();
    }

    public void Reload(IReadOnlyList<PropertyKey> keys, IReadOnlyDictionary<string, string> values)
    {
        var rows = new List<ScaffoldPropertyRow>();
        foreach (var key in keys)
        {
            values.TryGetValue(key.Key, out var value);
            rows.Add(new ScaffoldPropertyRow
            {
                Label = key.Label,
                ValueType = key.ValueType,
                Unit = key.Unit,
                Value = value ?? ""
            });
        }

        PropertyGrid.ItemsSource = rows;
    }

    public sealed class ScaffoldPropertyRow
    {
        public string Label { get; set; } = "";

        public string ValueType { get; set; } = "";

        public string Unit { get; set; } = "";

        public string Value { get; set; } = "";
    }
}
