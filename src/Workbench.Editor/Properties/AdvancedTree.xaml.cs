using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Data.Common;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Syncfusion.UI.Xaml.Grid;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class AdvancedTree : UserControl
{
    private ObservableCollection<PropertyNode> _roots = new();

    private readonly List<PropertyNode> _properties = new();

    private readonly HashSet<PropertyNode> _entered = new();

    private string? _token;

    private bool _panelHooked;

    private bool _listQuieted;

    public AdvancedTree()
    {
        InitializeComponent();
        ApplyColumns();
    }

    public void Reload(IReadOnlyList<PropertyKey> keys, IReadOnlyDictionary<string, AppCatalog.ScaffoldBag> bag)
    {
        _ = keys;
        _ = bag;
        Load(SelectedToken());
    }

    private void Shown(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (!IsVisible)
            return;

        HookPanel();
        Dispatcher.BeginInvoke(new Action(Reveal), DispatcherPriority.Loaded);
    }

    private void NodeSelected(object sender, GridSelectionChangedEventArgs e)
    {
        SyncPanel(PropertyTree.SelectedItem as PropertyNode);
    }

    private void Load(string? token)
    {
        _token = token;
        var roots = new ObservableCollection<PropertyNode>();
        _properties.Clear();
        IReadOnlyList<string> layers;
        try
        {
            layers = new AppCatalog().ReadPropertyLayers();
        }
        catch (Exception error) when (CatalogFault(error))
        {
            layers = Array.Empty<string>();
        }

        foreach (var layer in layers)
        {
            if (string.IsNullOrEmpty(layer))
                continue;

            IReadOnlyList<PropertyRecord> rows;
            try
            {
                rows = new AppCatalog().ReadPropertyRows(layer);
            }
            catch (Exception error) when (CatalogFault(error))
            {
                rows = Array.Empty<PropertyRecord>();
            }

            var parent = new PropertyNode(true)
            {
                IsCategory = true,
                Name = layer,
                Label = layer,
                Children = new ObservableCollection<PropertyNode>()
            };
            foreach (var record in rows)
            {
                if (record is null || string.IsNullOrEmpty(record.Key))
                    continue;

                var units = record.Units ?? "";
                var child = new PropertyNode(record.Locked)
                {
                    Key = record.Key,
                    Category = layer,
                    Name = record.Label ?? "",
                    Label = record.Label ?? "",
                    ValueType = record.ValueType ?? "",
                    Formula = record.Formula ?? "",
                    InputUnit = units,
                    OutputUnit = units,
                    Source = new PropertyKey
                    {
                        Key = record.Key,
                        Label = record.Label ?? "",
                        ValueType = record.ValueType ?? "",
                        Unit = units
                    }
                };
                parent.Children!.Add(child);
                _properties.Add(child);
            }

            if (parent.Children!.Count == 0)
                continue;

            roots.Add(parent);
        }

        foreach (var property in _properties)
            property.Result = DisplayResult(property);

        _roots = roots;
        PropertyTree.ItemsSource = roots;
        PropertyTree.ExpandAllNodes();
        PropertyTree.SelectedItem = string.IsNullOrEmpty(token) ? null : FindToken(token);
    }

    private void Reveal()
    {
        Fit();
        PropertyTree.ExpandAllNodes();
        PropertyTree.SelectedItem = string.IsNullOrEmpty(_token) ? null : FindToken(_token);
    }

    private string DisplayResult(PropertyNode node)
    {
        if (node.IsCategory)
            return "";

        if (TryEvaluate(node.Formula, out var result))
            return result.ToString("0.########", CultureInfo.InvariantCulture);

        if (string.Equals(node.Key, AppCatalog.LinearTotalKey, StringComparison.Ordinal))
            return "0";

        return "";
    }

    private void HookPanel()
    {
        var view = PanelView();
        if (view is null || _panelHooked)
            return;

        _panelHooked = true;
        view.LayoutUpdated += (_, _) => Fit();
    }

    private void Fit()
    {
        if (!IsVisible)
            return;

        var view = PanelView();
        if (view is null)
            return;

        if (!_listQuieted)
            _listQuieted = QuietList(view);

        var width = PanelWidth(view);
        if (width <= 0 || Math.Abs(Margin.Right - width) < 0.5)
            return;

        Margin = new Thickness(0, 0, width, 0);
    }

    private void SyncPanel(PropertyNode? node)
    {
        var view = PanelView();
        if (view is null)
            return;

        if (!_listQuieted)
            _listQuieted = QuietList(view);

        Select(view, Match(view, node));
    }

    private void Push(PropertyNode node)
    {
        var view = PanelView();
        if (view is null)
            return;

        var match = Match(view, node);
        if (match is not null)
            Copy(match, node);

        Select(view, match);
    }

    private AdvancedTree? PanelView()
    {
        return null;
    }

    private static bool QuietList(AdvancedTree view)
    {
        return false;
    }

    private static double PanelWidth(AdvancedTree view)
    {
        return 0;
    }

    private static void Select(AdvancedTree view, object? match)
    {
    }

    private static object? Match(AdvancedTree view, PropertyNode? node)
    {
        return null;
    }

    private static void Copy(object item, PropertyNode node)
    {
        var type = item.GetType();
        Put(type, item, "Name", node.Name);
        Put(type, item, "Label", node.Label);
        Put(type, item, "ValueType", node.ValueType);
        Put(type, item, "Formula", node.Formula);
        Put(type, item, "InputUnit", node.InputUnit);
        Put(type, item, "OutputUnit", node.OutputUnit);
        if (type.GetProperty("Source")?.GetValue(item) is PropertyKey source)
        {
            source.Label = node.Label ?? "";
            source.ValueType = node.ValueType ?? "";
        }
    }

    private static void Put(Type type, object item, string name, string? value)
    {
        type.GetProperty(name)?.SetValue(item, value ?? "");
    }

    private string? SelectedToken()
    {
        if (PropertyTree.SelectedItem is not PropertyNode node)
            return _token;

        return node.IsCategory ? "c:" + node.Name : "p:" + node.Key;
    }

    private PropertyNode? FindToken(string token)
    {
        foreach (var parent in _roots)
        {
            if (string.Equals(token, "c:" + parent.Name, StringComparison.Ordinal))
                return parent;

            foreach (var child in parent.Children!)
            {
                if (string.Equals(token, "p:" + child.Key, StringComparison.Ordinal))
                    return child;
            }
        }

        return null;
    }

    private static Dictionary<string, string> ReadFormulas()
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            foreach (var row in new AppCatalog().ReadProperties())
            {
                if (row is null || string.IsNullOrEmpty(row.Key))
                    continue;

                map[row.Key] = row.Formula ?? "";
            }
        }
        catch (Exception error) when (CatalogFault(error))
        {
        }

        return map;
    }

    private static bool Catalog(Func<bool> action)
    {
        try
        {
            return action();
        }
        catch (Exception error) when (CatalogFault(error))
        {
            return false;
        }
    }

    private static bool CatalogFault(Exception error)
    {
        return error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException;
    }

    private bool TryEvaluate(string? formula, out double result)
    {
        return FormulaEvaluator.TryEvaluate(formula, Lookup, out result);
    }

    private double? Lookup(string name)
    {
        var wanted = name.Trim();
        if (wanted.StartsWith("!", StringComparison.Ordinal))
            return InstancePrimitives.Value(wanted);

        PropertyNode? match = null;
        foreach (var node in _properties)
        {
            if (!string.Equals((node.Label ?? "").Trim(), wanted, StringComparison.Ordinal)
                && !string.Equals((node.Name ?? "").Trim(), wanted, StringComparison.Ordinal)
                && !string.Equals((node.Key ?? "").Trim(), wanted, StringComparison.Ordinal))
                continue;

            match = node;
            break;
        }

        if (match is null)
            return null;

        if (string.IsNullOrEmpty(match.Formula))
            return TryQuantity(match.Result, out var plain) ? plain : 0;

        if (!_entered.Add(match))
            return 0;

        try
        {
            TryEvaluate(match.Formula, out var result);
            return result;
        }
        finally
        {
            _entered.Remove(match);
        }
    }

    private static bool TryQuantity(string? text, out double value)
    {
        var source = (text ?? "").Trim();
        if (source.Length == 0)
        {
            value = 0;
            return true;
        }

        if (double.TryParse(source, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
            return true;

        var end = 0;
        if (source[0] == '+' || source[0] == '-')
            end = 1;

        var digits = false;
        var dot = false;
        for (; end < source.Length; end++)
        {
            if (char.IsDigit(source[end]))
            {
                digits = true;
                continue;
            }

            if (source[end] == '.' && !dot)
            {
                dot = true;
                continue;
            }

            break;
        }

        if (!digits)
        {
            value = 0;
            return false;
        }

        return double.TryParse(
            source[..end],
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out value);
    }

    public sealed class PropertyNode : INotifyPropertyChanged
    {
        private bool _locked;

        private string _name = "";

        private string _label = "";

        private string _type = "";

        private string _formula = "";

        private string _input = "";

        private string _output = "";

        private string _result = "";

        public PropertyNode(bool locked)
        {
            _locked = locked;
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        public ObservableCollection<PropertyNode>? Children { get; set; }

        public bool IsCategory { get; set; }

        public string Key { get; set; } = "";

        public string Category { get; set; } = "";

        public bool JobLevel { get; set; }

        public PropertyKey Source { get; set; } = new();

        public bool Locked
        {
            get => _locked;
            set
            {
                if (value == _locked)
                    return;

                _locked = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Locked)));
            }
        }

        public bool CanRename => IsCategory ? !_locked : !_locked && !JobLevel;

        public string Name
        {
            get => _name;
            set => Set(ref _name, value);
        }

        public string Label
        {
            get => _label;
            set => Set(ref _label, value);
        }

        public string ValueType
        {
            get => _type;
            set => Set(ref _type, value);
        }

        public string Formula
        {
            get => _formula;
            set => Set(ref _formula, value);
        }

        public string InputUnit
        {
            get => _input;
            set => Set(ref _input, value);
        }

        public string OutputUnit
        {
            get => _output;
            set => Set(ref _output, value);
        }

        public string Result
        {
            get => _result;
            set => Set(ref _result, value);
        }

        private void Set(ref string field, string? value, [CallerMemberName] string? property = null)
        {
            var next = value ?? "";
            if (field == next)
                return;

            field = next;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
        }
    }
}
