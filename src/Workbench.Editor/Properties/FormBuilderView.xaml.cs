using System.Windows;
using System.Windows.Controls;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class FormBuilderView : UserControl
{
    private readonly List<PropertyKey> _rows = new();

    public FormBuilderView()
    {
        InitializeComponent();
    }

    public void Reload(IReadOnlyList<PropertyKey> keys)
    {
        var incoming = new Dictionary<string, PropertyKey>(StringComparer.Ordinal);
        foreach (var key in keys)
            incoming[key.Key] = key;

        if (_rows.Count == 0)
        {
            _rows.AddRange(keys);
        }
        else
        {
            for (var index = 0; index < _rows.Count; index++)
            {
                if (incoming.TryGetValue(_rows[index].Key, out var fresh))
                    _rows[index] = fresh;
            }

            foreach (var key in keys)
            {
                if (_rows.All(row => !string.Equals(row.Key, key.Key, StringComparison.Ordinal)))
                    _rows.Add(key);
            }
        }

        var selected = PropertyList.SelectedIndex;
        PropertyList.ItemsSource = null;
        PropertyList.ItemsSource = _rows;
        if (selected >= 0 && selected < _rows.Count)
            PropertyList.SelectedIndex = selected;

        Publish();
    }

    private void MoveUpClick(object sender, RoutedEventArgs e)
    {
        Move(-1);
    }

    private void MoveDownClick(object sender, RoutedEventArgs e)
    {
        Move(1);
    }

    private void Move(int delta)
    {
        var index = PropertyList.SelectedIndex;
        var next = index + delta;
        if (index < 0 || next < 0 || next >= _rows.Count)
            return;

        var row = _rows[index];
        _rows.RemoveAt(index);
        _rows.Insert(next, row);
        PropertyList.ItemsSource = null;
        PropertyList.ItemsSource = _rows;
        PropertyList.SelectedIndex = next;
        Publish();
    }

    private void Publish()
    {
        if (Window.GetWindow(this) is MainWindow window)
            window.RememberFormOrder(_rows.Select(row => row.Key).ToList());
    }
}
