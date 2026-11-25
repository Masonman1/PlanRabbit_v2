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

    private bool _bagHeld;

    private BagSource _source = BagSource.None;

    private string _toolId = "";

    private GeometryInstance? _bagInstance;

    private enum BagSource
    {
        None,
        DefaultSet,
        Tool,
        Instance
    }

    public AdvancedTree()
    {
        InitializeComponent();
        ApplyColumns();
    }

    public void Reload(IReadOnlyList<PropertyKey> keys, IReadOnlyDictionary<string, AppCatalog.ScaffoldBag> bag)
    {
        _ = keys;
        _ = bag;
        if (FormOpener.IsOpen)
            HoldFormBag();
        else if (!_bagHeld)
            ReleaseBag();

        Load(SelectedToken());
    }

    private void HoldFormBag()
    {
        _bagHeld = true;
        _toolId = FormOpener.ToolId ?? "";
        _bagInstance = FormOpener.Instance;
        var kind = FormOpener.Kind;
        if (kind == FormBagKind.DefaultTool)
            _source = BagSource.DefaultSet;
        else if (kind == FormBagKind.CustomTool)
            _source = BagSource.Tool;
        else if (kind == FormBagKind.NewInstance)
            _source = ToolBagSource(_toolId) ? BagSource.Tool : BagSource.DefaultSet;
        else if (_bagInstance is not null)
            _source = BagSource.Instance;
        else
            _source = BagSource.None;
    }

    private void ReleaseBag()
    {
        _source = BagSource.None;
        _toolId = "";
        _bagInstance = null;
    }

    private static bool ToolBagSource(string toolId)
    {
        try
        {
            return new AppCatalog().CustomToolBag(toolId);
        }
        catch (Exception error) when (CatalogFault(error))
        {
            return false;
        }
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
        IReadOnlyList<PropertyRecord> rows;
        try
        {
            rows = ReadBag();
        }
        catch (Exception error) when (CatalogFault(error))
        {
            rows = Array.Empty<PropertyRecord>();
        }

        foreach (var record in rows)
        {
            if (record is null || string.IsNullOrEmpty(record.Label))
                continue;

            var units = record.Units ?? "";
            var node = new PropertyNode(record.Locked)
            {
                Key = record.Label,
                Name = record.Label,
                Label = record.Label,
                ValueType = record.ValueType ?? "",
                Formula = record.Formula ?? "",
                InputUnit = units,
                OutputUnit = units,
                AdvancedGroup = record.AdvancedGroup ?? ""
            };
            roots.Add(node);
            _properties.Add(node);
        }

        foreach (var property in _properties)
            property.Result = DisplayResult(property);

        _roots = roots;
        PropertyTree.ItemsSource = roots;
        PropertyTree.SelectedItem = string.IsNullOrEmpty(token) ? null : FindToken(token);
        TouchForm();
    }

    private IReadOnlyList<PropertyRecord> ReadBag()
    {
        var catalog = new AppCatalog();
        if (_source == BagSource.DefaultSet)
            return catalog.ReadDefaultProperties();

        if (_source == BagSource.Tool)
            return catalog.ReadToolBag(_toolId);

        if (_source == BagSource.Instance)
            return InstanceRecords();

        return Array.Empty<PropertyRecord>();
    }

    private IReadOnlyList<PropertyRecord> InstanceRecords()
    {
        var records = new List<PropertyRecord>();
        var instance = _bagInstance;
        if (instance is null || string.IsNullOrEmpty(instance.Id))
            return records;

        var path = JobFile();
        if (path is null)
            return records;

        var groups = InstanceAdvancedGroups(instance);
        foreach (var pair in new GeometryStore(path).ReadInstanceBag(instance.Id))
        {
            if (string.IsNullOrEmpty(pair.Key) || pair.Key.StartsWith("!", StringComparison.Ordinal))
                continue;

            records.Add(new PropertyRecord
            {
                Label = pair.Key,
                Formula = pair.Value ?? "",
                AdvancedGroup = FindRecord(groups, pair.Key)?.AdvancedGroup ?? ""
            });
        }

        foreach (var label in new[] { "!LinearTotal", "!PointCount", "!SegmentCount" })
        {
            records.Add(new PropertyRecord
            {
                Label = label,
                Formula = InstancePrimitives.Value(label).ToString(CultureInfo.InvariantCulture),
                AdvancedGroup = FindRecord(groups, label)?.AdvancedGroup ?? ""
            });
        }

        return records;
    }

    private IReadOnlyList<PropertyRecord> InstanceAdvancedGroups(GeometryInstance instance)
    {
        var rows = new List<PropertyRecord>();
        try
        {
            var catalog = new AppCatalog();
            if (ToolBagSource(instance.ToolId ?? ""))
                rows.AddRange(catalog.ReadToolBag(instance.ToolId ?? ""));
            else
                rows.AddRange(catalog.ReadTypeProperties(instance.Type));

            foreach (var display in catalog.ReadPrimitiveDisplays())
            {
                if (display is null || string.IsNullOrEmpty(display.Label))
                    continue;

                rows.Add(new PropertyRecord
                {
                    Label = display.Label,
                    AdvancedGroup = display.AdvancedGroup ?? ""
                });
            }
        }
        catch (Exception error) when (CatalogFault(error))
        {
            return rows;
        }

        return rows;
    }

    private static void TouchForm()
    {
        var kind = FormOpener.Kind;
        if (kind != FormBagKind.CustomTool && kind != FormBagKind.ExistingInstance)
            return;

        if (Application.Current is null)
            return;

        foreach (Window window in Application.Current.Windows)
        {
            if (window is FormDialog form && form.IsLoaded)
                form.ApplySurface();
        }
    }

    private static string? JobFile()
    {
        if (!JobStore.IsOpen || string.IsNullOrWhiteSpace(JobStore.OpenFolder))
            return null;

        return Path.Combine(JobStore.OpenFolder, "project.sqlite");
    }

    private void Reveal()
    {
        Fit();
        PropertyTree.SelectedItem = string.IsNullOrEmpty(_token) ? null : FindToken(_token);
    }

    private string DisplayResult(PropertyNode node)
    {
        if (TryEvaluate(node.Formula, out var result))
            return result.ToString("0.########", CultureInfo.InvariantCulture);

        if (string.Equals(node.Key, "!LinearTotal", StringComparison.Ordinal))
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

        return "p:" + node.Key;
    }

    private PropertyNode? FindToken(string token)
    {
        foreach (var node in _roots)
        {
            if (string.Equals(token, "p:" + node.Key, StringComparison.Ordinal))
                return node;
        }

        return null;
    }

    private Dictionary<string, string> ReadFormulas()
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            foreach (var row in ReadBag())
            {
                if (row is null || string.IsNullOrEmpty(row.Label))
                    continue;

                map[row.Label] = row.Formula ?? "";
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

        private string _advancedGroup = "";

        public PropertyNode(bool locked)
        {
            _locked = locked;
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        public string Key { get; set; } = "";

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

        public string AdvancedGroup
        {
            get => _advancedGroup;
            set => Set(ref _advancedGroup, value);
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
