using System.Windows;
using System.Windows.Controls;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class AdvancedView : UserControl
{
    private readonly List<ScaffoldPropertyRow> _rows = new();

    public AdvancedView()
    {
        InitializeComponent();
    }

    public void Reload(IReadOnlyList<PropertyKey> keys, IReadOnlyDictionary<string, AppCatalog.ScaffoldBag> bag)
    {
        _rows.Clear();
        foreach (var key in keys)
        {
            bag.TryGetValue(key.Key, out var stored);
            stored ??= new AppCatalog.ScaffoldBag();
            _rows.Add(new ScaffoldPropertyRow
            {
                Label = key.Label,
                ValueType = key.ValueType,
                Unit = stored.Unit,
                Value = stored.Value
            });
        }

        PropertyGrid.ItemsSource = null;
        PropertyGrid.ItemsSource = _rows;
    }

    private void FormBuilderClick(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this) is MainWindow window)
            window.ShowFormBuilder();
    }

    public sealed class ScaffoldPropertyRow
    {
        public string Label { get; set; } = "";

        public string ValueType { get; set; } = "";

        public string Unit { get; set; } = "";

        public string Value { get; set; } = "";
    }
}
