using System.ComponentModel;
using System.Data.Common;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class AdvancedView : UserControl
{
    private readonly List<ScaffoldPropertyRow> _rows = new();

    private bool _showing;

    private string _detailKey = "";

    public AdvancedView()
    {
        InitializeComponent();
    }

    public void Reload(IReadOnlyList<PropertyKey> keys, IReadOnlyDictionary<string, AppCatalog.ScaffoldBag> bag)
    {
        _showing = true;
        _rows.Clear();
        foreach (var key in keys)
        {
            bag.TryGetValue(key.Key, out var stored);
            stored ??= new AppCatalog.ScaffoldBag();
            _rows.Add(new ScaffoldPropertyRow
            {
                Key = key.Key,
                Label = key.Label,
                ValueType = key.ValueType,
                Unit = stored.Unit,
                Value = stored.Value,
                FormVisibility = stored.FormVisibility
            });
        }

        PropertyGrid.ItemsSource = null;
        PropertyGrid.ItemsSource = _rows;
        PropertyGrid.SelectedIndex = _rows.Count == 0 ? -1 : 0;
        _showing = false;
        ShowDetail(PropertyGrid.SelectedItem as ScaffoldPropertyRow);
    }

    private void PropertyGridSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_showing)
            return;

        ApplyDetail();
        ShowDetail(PropertyGrid.SelectedItem as ScaffoldPropertyRow);
    }

    private void DetailLostFocus(object sender, RoutedEventArgs e)
    {
        ApplyDetail();
    }

    private void DetailChanged(object sender, RoutedEventArgs e)
    {
        ApplyDetail();
    }

    private void ShowDetail(ScaffoldPropertyRow? row)
    {
        _showing = true;
        _detailKey = row?.Key ?? "";
        UnitBox.Text = row?.Unit ?? "";
        FormVisibilityBox.IsChecked = row is not null && row.FormVisibility;
        UnitBox.IsEnabled = row is not null;
        FormVisibilityBox.IsEnabled = row is not null;
        _showing = false;
    }

    private void ApplyDetail()
    {
        if (_showing || _detailKey.Length == 0)
            return;

        Dictionary<string, AppCatalog.ScaffoldBag> bag;
        try
        {
            bag = new AppCatalog().LoadScaffoldBag();
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            return;
        }

        if (!bag.TryGetValue(_detailKey, out var row))
            return;

        row.Unit = UnitBox.Text ?? "";
        row.FormVisibility = FormVisibilityBox.IsChecked == true;
        try
        {
            new AppCatalog().SaveToolBag(bag);
        }
        catch (Exception error) when (error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException)
        {
            return;
        }

        foreach (var item in _rows)
        {
            if (!string.Equals(item.Key, _detailKey, StringComparison.Ordinal))
                continue;

            item.Unit = row.Unit;
            item.FormVisibility = row.FormVisibility;
            break;
        }
    }

    public sealed class ScaffoldPropertyRow : INotifyPropertyChanged
    {
        private string _unit = "";

        public string Key { get; set; } = "";

        public string Label { get; set; } = "";

        public string ValueType { get; set; } = "";

        public string Unit
        {
            get => _unit;
            set
            {
                if (string.Equals(_unit, value, StringComparison.Ordinal))
                    return;

                _unit = value ?? "";
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Unit)));
            }
        }

        public string Value { get; set; } = "";

        public bool FormVisibility { get; set; }

        public event PropertyChangedEventHandler? PropertyChanged;
    }
}
