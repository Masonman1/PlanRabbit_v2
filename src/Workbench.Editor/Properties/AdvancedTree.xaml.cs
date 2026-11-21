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

    private IReadOnlyList<PropertyKey>? _keys;

    private IReadOnlyDictionary<string, AppCatalog.ScaffoldBag>? _bag;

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
        _keys = keys;
        _bag = bag;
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
        CategoryGrid grid;
        try
        {
            grid = new AppCatalog().ReadCategoryGrid();
        }
        catch (Exception error) when (CatalogFault(error))
        {
            grid = new CategoryGrid();
        }

        var formulas = ReadFormulas();
        var known = ReadKnown();
        foreach (var category in grid.Categories)
        {
            if (string.IsNullOrEmpty(category.Name))
                continue;

            var parent = new PropertyNode(category.Locked)
            {
                IsCategory = true,
                Name = category.Name,
                Children = new ObservableCollection<PropertyNode>()
            };
            foreach (var field in grid.Fields)
            {
                if (!string.Equals(field.Category, category.Name, StringComparison.Ordinal))
                    continue;

                if (string.IsNullOrEmpty(field.Key) || !Included(field.Key))
                    continue;

                formulas.TryGetValue(field.Key, out var expression);
                var source = FindKey(known, field.Key);
                var label = source is null ? field.Name ?? "" : source.Label ?? "";
                var type = source is null ? "" : source.ValueType ?? "";
                source ??= new PropertyKey
                {
                    Key = field.Key,
                    Label = label,
                    ValueType = type
                };
                var child = new PropertyNode(field.Locked)
                {
                    Key = field.Key,
                    Category = category.Name,
                    Name = field.Name ?? "",
                    Label = label,
                    ValueType = type,
                    Formula = expression ?? "",
                    InputUnit = field.InputUnit ?? "",
                    OutputUnit = field.OutputUnit ?? "",
                    JobLevel = field.JobLevel,
                    Source = source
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

    private bool Included(string key)
    {
        if (FormOpener.HasBag)
        {
            if (_keys is null)
                return false;

            foreach (var row in _keys)
            {
                if (row is not null && string.Equals(row.Key, key, StringComparison.Ordinal))
                    return true;
            }

            return false;
        }

        return MainWindow.IsScaffoldKey(key);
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

    private void RefreshView()
    {
        var view = PanelView();
        if (view is null || _keys is null || _bag is null)
            return;

        view.Reload(_keys, _bag);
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

    private static string Text(Type type, object item, string name)
    {
        return type.GetProperty(name)?.GetValue(item) as string ?? "";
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

    private Dictionary<string, PropertyKey> ReadKnown()
    {
        var known = new Dictionary<string, PropertyKey>(StringComparer.Ordinal);
        if (_keys is not null)
        {
            foreach (var key in _keys)
            {
                if (key is not null && !string.IsNullOrEmpty(key.Key))
                    known[key.Key] = key;
            }
        }

        try
        {
            foreach (var key in new AppCatalog().LoadPropertyKeys())
            {
                if (string.IsNullOrEmpty(key.Key) || known.ContainsKey(key.Key))
                    continue;

                known[key.Key] = key;
            }
        }
        catch (Exception error) when (CatalogFault(error))
        {
        }

        return known;
    }

    private static PropertyKey? FindKey(Dictionary<string, PropertyKey> known, string key)
    {
        if (known.TryGetValue(key, out var found))
            return found;

        return null;
    }

    private static Dictionary<string, string> ReadFormulas()
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            foreach (var definition in new AppCatalog().LoadDefinitions())
            {
                if (!string.Equals(definition.Kind, "all", StringComparison.Ordinal))
                    continue;

                map[definition.Key] = definition.Expression ?? "";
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
        var reader = new FormulaReader(formula ?? "", Lookup);
        if (!reader.TryExpression(out result) || !reader.Finished)
        {
            result = 0;
            return false;
        }

        if (double.IsNaN(result) || double.IsInfinity(result))
        {
            result = 0;
            return false;
        }

        return true;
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

    private static bool IsKeyStart(char letter)
    {
        return letter == '_' || char.IsLetter(letter);
    }

    private sealed class FormulaReader
    {
        private readonly string _text;

        private readonly Func<string, double?> _lookup;

        private int _index;

        public FormulaReader(string text, Func<string, double?> lookup)
        {
            _text = text;
            _lookup = lookup;
        }

        public bool Finished
        {
            get
            {
                Skip();
                return _index >= _text.Length;
            }
        }

        public bool TryExpression(out double value)
        {
            if (!TryTerm(out value))
                return false;

            while (true)
            {
                Skip();
                var op = Peek();
                if (op != '+' && op != '-')
                    return true;

                _index++;
                if (!TryTerm(out var right))
                    return false;

                value = op == '+' ? value + right : value - right;
            }
        }

        private bool TryTerm(out double value)
        {
            if (!TryUnary(out value))
                return false;

            while (true)
            {
                Skip();
                var op = Peek();
                if (op != '*' && op != '/')
                    return true;

                _index++;
                if (!TryUnary(out var right))
                    return false;

                if (op == '*')
                {
                    value *= right;
                    continue;
                }

                if (right == 0)
                    return false;

                value /= right;
            }
        }

        private bool TryUnary(out double value)
        {
            Skip();
            if (Peek() != '-')
                return TryPrimary(out value);

            _index++;
            if (!TryUnary(out value))
                return false;

            value = -value;
            return true;
        }

        private bool TryPrimary(out double value)
        {
            Skip();
            value = 0;
            var current = Peek();
            if (current == '(')
            {
                _index++;
                if (!TryExpression(out value))
                    return false;

                Skip();
                if (Peek() != ')')
                    return false;

                _index++;
                return true;
            }

            if (IsNumberStart(current))
                return TryNumber(out value);

            if (current == '[' || current == '!' || IsKeyStart(current))
                return TryName(out value);

            return false;
        }

        private bool TryNumber(out double value)
        {
            var start = _index;
            var dot = false;
            while (_index < _text.Length)
            {
                var current = _text[_index];
                if (char.IsDigit(current))
                {
                    _index++;
                    continue;
                }

                if (current == '.' && !dot)
                {
                    dot = true;
                    _index++;
                    continue;
                }

                break;
            }

            return double.TryParse(
                _text[start.._index],
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out value);
        }

        private bool TryName(out double value)
        {
            var start = _index;
            if (!TakeName())
            {
                value = 0;
                return false;
            }

            var name = _text[start.._index].Replace("[", "").Replace("]", "");
            var found = _lookup(name);
            if (found is null)
            {
                value = 0;
                return false;
            }

            value = found.Value;
            return true;
        }

        private bool TakeName()
        {
            var mark = _index;
            SkipBrackets();
            if (!TakeWord())
            {
                _index = mark;
                return false;
            }

            while (true)
            {
                var word = _index;
                var spaced = false;
                while (_index < _text.Length && _text[_index] == ' ')
                {
                    _index++;
                    spaced = true;
                }

                SkipBrackets();
                if (!spaced || !TakeWord())
                {
                    _index = word;
                    break;
                }
            }

            SkipBrackets();
            return true;
        }

        private void SkipBrackets()
        {
            while (_index < _text.Length && (_text[_index] == '[' || _text[_index] == ']'))
                _index++;
        }

        private bool TakeWord()
        {
            if (_index >= _text.Length || !IsNameChar(_text[_index]))
                return false;

            _index++;
            while (_index < _text.Length && IsNameChar(_text[_index]))
                _index++;

            return true;
        }

        private static bool IsNameChar(char letter)
        {
            return letter == '!' || letter == '_' || char.IsLetter(letter) || char.IsDigit(letter);
        }

        private bool IsNumberStart(char current)
        {
            if (char.IsDigit(current))
                return true;

            return current == '.'
                && _index + 1 < _text.Length
                && char.IsDigit(_text[_index + 1]);
        }

        private void Skip()
        {
            while (_index < _text.Length && char.IsWhiteSpace(_text[_index]))
                _index++;
        }

        private char Peek()
        {
            return _index < _text.Length ? _text[_index] : '\0';
        }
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
