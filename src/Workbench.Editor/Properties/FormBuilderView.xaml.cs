using System.Windows;
using System.Windows.Controls;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class FormBuilderView : UserControl
{
    private readonly List<FormRow> _rows = new();

    private bool _filling;

    public FormBuilderView()
    {
        InitializeComponent();
    }

    public void Reload(IReadOnlyList<PropertyKey> keys)
    {
        var incoming = new Dictionary<string, PropertyKey>(StringComparer.Ordinal);
        foreach (var key in keys)
        {
            if (string.IsNullOrEmpty(key.Key))
                continue;

            incoming[key.Key] = key;
        }

        for (var index = _rows.Count - 1; index >= 0; index--)
        {
            if (!incoming.ContainsKey(_rows[index].Source.Key))
                _rows.RemoveAt(index);
        }

        for (var index = 0; index < _rows.Count; index++)
        {
            if (incoming.TryGetValue(_rows[index].Source.Key, out var fresh))
                _rows[index].Source = fresh;
        }

        foreach (var key in keys)
        {
            if (string.IsNullOrEmpty(key.Key))
                continue;

            if (_rows.Exists(row => string.Equals(row.Source.Key, key.Key, StringComparison.Ordinal)))
                continue;

            _rows.Add(new FormRow
            {
                Source = key,
                OnForm = Marked(key.Key)
            });
        }

        var selected = (PropertyList.SelectedItem as FormRow)?.Source.Key;
        Bind(selected);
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
        Bind(row.Source.Key);
    }

    private void OnFormClick(object sender, RoutedEventArgs e)
    {
        if (_filling)
            return;

        if (sender is CheckBox box && box.DataContext is FormRow row)
        {
            row.OnForm = box.IsChecked == true;
            PropertyList.SelectedItem = row;
        }

        Publish();
    }

    private void Bind(string? selected)
    {
        _filling = true;
        PropertyList.ItemsSource = null;
        PropertyList.ItemsSource = _rows;
        if (!string.IsNullOrEmpty(selected))
        {
            for (var index = 0; index < _rows.Count; index++)
            {
                if (!string.Equals(_rows[index].Source.Key, selected, StringComparison.Ordinal))
                    continue;

                PropertyList.SelectedIndex = index;
                break;
            }
        }

        _filling = false;
        Publish();
    }

    private bool Marked(string key)
    {
        if (Window.GetWindow(this) is MainWindow window)
            return window.ShowsOnForm(key);

        return MainWindow.IsScaffoldKey(key);
    }

    private void Publish()
    {
        ShowPreview();
        if (Window.GetWindow(this) is not MainWindow window)
            return;

        var order = new List<string>();
        var shown = new List<string>();
        foreach (var row in _rows)
        {
            if (string.IsNullOrEmpty(row.Source.Key))
                continue;

            order.Add(row.Source.Key);
            if (row.OnForm)
                shown.Add(row.Source.Key);
        }

        window.RememberFormLayout(order, shown);
    }

    private void ShowPreview()
    {
        Preview.Children.Clear();
        Preview.RowDefinitions.Clear();
        var row = 0;
        foreach (var item in _rows)
        {
            if (!item.OnForm || string.IsNullOrEmpty(item.Source.Key))
                continue;

            Preview.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var caption = new TextBlock
            {
                Text = item.Label,
                VerticalAlignment = VerticalAlignment.Center
            };
            var editor = FormFields.Create(item.Source, "");
            Grid.SetRow(caption, row);
            Grid.SetColumn(caption, 0);
            Grid.SetRow(editor, row);
            Grid.SetColumn(editor, 1);
            Preview.Children.Add(caption);
            Preview.Children.Add(editor);
            row++;
        }
    }

    public sealed class FormRow
    {
        public PropertyKey Source { get; set; } = new();

        public string Label
        {
            get
            {
                if (string.IsNullOrEmpty(Source.Label))
                    return Source.Key;

                return Source.Label;
            }
        }

        public bool OnForm { get; set; }
    }
}
