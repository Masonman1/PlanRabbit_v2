using System.Collections.ObjectModel;
using System.Data.Common;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Workbench.Data;
using Workbench.Domain;

namespace Workbench.Editor;

public partial class PropertiesDialog : Window
{
    private readonly FormBagKind _kind;

    private readonly string _toolId;

    private readonly GeometryInstance? _instance;

    private readonly string _folder;

    private readonly IReadOnlyList<PropertyKey> _keys;

    private readonly string _quantity;

    private readonly FormView _form = new();

    private readonly AdvancedTree _advanced = new();

    private readonly InputView _input = new();

    private readonly FormBuilderView _builder = new();

    private FormSheet _sheet;

    private string _toolName = "";

    private bool _loaded;

    private PropertiesDialog(
        IReadOnlyList<PropertyKey> keys,
        string refusal,
        string quantity,
        FormBagKind kind,
        string toolId,
        GeometryInstance? instance,
        Window owner,
        string folder)
    {
        InitializeComponent();
        _keys = keys ?? Array.Empty<PropertyKey>();
        _quantity = string.IsNullOrEmpty(quantity) ? "0" : quantity;
        _kind = kind;
        _toolId = toolId ?? "";
        _instance = instance;
        _folder = folder ?? "";
        Rows = new ObservableCollection<AdvancedTree.AdvancedRow>();
        _sheet = new FormSheet(Rows, "", "");
        Target = TargetFor(kind, instance, _toolId);
        if (kind is FormBagKind.NewInstance or FormBagKind.ExistingInstance)
            FormBuilderButton.Visibility = Visibility.Collapsed;
        if (owner.IsVisible)
        {
            Owner = owner;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        else
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        Host.Children.Add(_form);
        Host.Children.Add(_advanced);
        Host.Children.Add(_input);
        Host.Children.Add(_builder);
        LoadRows();
        ShowForm(refusal);
    }

    internal ObservableCollection<AdvancedTree.AdvancedRow> Rows { get; }

    internal ComputeTarget Target { get; }

    internal static bool Show(
        Window owner,
        IReadOnlyList<PropertyKey> keys,
        string refusal,
        string quantity,
        FormBagKind kind,
        string toolId,
        GeometryInstance? instance,
        string folder)
    {
        var dialog = new PropertiesDialog(
            keys,
            refusal,
            string.IsNullOrEmpty(quantity) ? "0" : quantity,
            kind,
            toolId,
            instance,
            owner,
            folder);
        return dialog.ShowDialog() == true;
    }

    internal void Recompute()
    {
        var items = new List<(string? Name, string? Formula)>();
        foreach (var row in Rows)
            items.Add((row.Name, row.Formula));

        var results = FormulaMath.Results(items, Target);
        foreach (var row in Rows)
        {
            var name = row.Name ?? "";
            row.Result = results.TryGetValue(name, out var text) ? text : "";
        }
    }

    private void FormClick(object sender, RoutedEventArgs e)
    {
        CommitViews();
        ShowForm("");
    }

    private void AdvancedClick(object sender, RoutedEventArgs e)
    {
        CommitViews();
        _form.Visibility = Visibility.Collapsed;
        _input.Visibility = Visibility.Collapsed;
        _advanced.Visibility = Visibility.Visible;
        _builder.Visibility = Visibility.Collapsed;
        _advanced.Show(Rows, Target, ItemForm());
    }

    private void InputClick(object sender, RoutedEventArgs e)
    {
        CommitViews();
        _form.Visibility = Visibility.Collapsed;
        _advanced.Visibility = Visibility.Collapsed;
        _builder.Visibility = Visibility.Collapsed;
        _input.Visibility = Visibility.Visible;
        _input.Show(Rows, Target);
    }

    private void FormBuilderClick(object sender, RoutedEventArgs e)
    {
        if (_kind is FormBagKind.NewInstance or FormBagKind.ExistingInstance)
            return;

        CommitViews();
        _form.Visibility = Visibility.Collapsed;
        _advanced.Visibility = Visibility.Collapsed;
        _input.Visibility = Visibility.Collapsed;
        _builder.Visibility = Visibility.Visible;
        _builder.Show(_sheet);
    }

    private void SaveClick(object sender, RoutedEventArgs e)
    {
        CommitViews();
        Focus();
        if (!_loaded)
            return;

        try
        {
            Write();
        }
        catch (Exception error) when (Fault(error))
        {
            var message = string.IsNullOrEmpty(error.Message) ? "The value was not saved." : error.Message;
            MessageBox.Show(this, message, "Properties", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        DialogResult = true;
    }

    private void CommitViews()
    {
        _advanced.Commit();
        _input.Commit();
    }

    private void ShowForm(string refusal)
    {
        _advanced.Visibility = Visibility.Collapsed;
        _input.Visibility = Visibility.Collapsed;
        _form.Visibility = Visibility.Visible;
        _builder.Visibility = Visibility.Collapsed;
        _form.Show(
            Rows,
            Target,
            _kind,
            _quantity,
            _keys,
            refusal,
            () => _toolName,
            text => _toolName = text ?? "",
            _sheet,
            _toolId);
    }

    private void LoadRows()
    {
        try
        {
            var catalog = new AppCatalog();
            if (_kind is FormBagKind.DefaultTool or FormBagKind.CustomTool)
                _toolName = catalog.ReadToolName(_toolId);

            IReadOnlyList<PropertyRecord> source;
            if (_kind == FormBagKind.NewInstance)
            {
                if (_instance is null)
                {
                    SaveButton.IsEnabled = false;
                    return;
                }

                source = new GeometryStore(JobPath()).ReadInstanceSeed(_instance, catalog);
            }
            else if (_kind == FormBagKind.ExistingInstance)
            {
                if (_instance is null || string.IsNullOrEmpty(_instance.Id))
                {
                    SaveButton.IsEnabled = false;
                    return;
                }

                source = new GeometryStore(JobPath()).ReadInstanceProperties(_instance.Id);
            }
            else if (_kind == FormBagKind.CustomTool)
            {
                source = catalog.ReadToolBag(_toolId);
            }
            else
            {
                source = catalog.ReadToolProperties(_toolId);
            }

            foreach (var record in source)
            {
                if (record is null || string.IsNullOrEmpty(record.Label))
                    continue;

                if (_kind is FormBagKind.NewInstance or FormBagKind.ExistingInstance
                    && AdvancedTree.Primitive(record.Label))
                    continue;

                Rows.Add(ToRow(record));
            }

            if (_kind == FormBagKind.NewInstance)
            {
                var name = Find(AppCatalog.ScaffoldName);
                if (name is not null && (name.Formula ?? "").Length == 0)
                    name.Formula = catalog.ReadToolName(_toolId);
            }

            var grid = catalog.ReadFormGrid(_toolId);
            _sheet = new FormSheet(Rows, grid.Width, grid.Height);
            foreach (var row in Rows)
                row.PropertyChanged += FormChecked;

            Recompute();
            _loaded = true;
        }
        catch (Exception error) when (Fault(error))
        {
            Rows.Clear();
            _loaded = false;
            SaveButton.IsEnabled = false;
        }
    }

    private void Write()
    {
        if (_kind == FormBagKind.NewInstance)
        {
            if (_instance is null || _folder.Length == 0)
                throw new InvalidOperationException("Job is not open.");

            new GeometryStore(JobPath()).WriteInstance(
                _instance,
                Formula(AppCatalog.ScaffoldName),
                Formula(AppCatalog.ScaffoldColor),
                Records());
            return;
        }

        if (_kind == FormBagKind.ExistingInstance)
        {
            if (_instance is null || string.IsNullOrEmpty(_instance.Id) || _folder.Length == 0)
                throw new InvalidOperationException("Job is not open.");

            new GeometryStore(JobPath()).SaveInstanceRows(_instance.Id, Drafts());
            return;
        }

        new AppCatalog().SaveTool(
            new ToolTemplate
            {
                Id = _toolId,
                IsDefault = _kind == FormBagKind.DefaultTool ? 1 : 0
            },
            _toolName,
            Drafts(),
            _sheet.GridWidth,
            _sheet.GridHeight);
    }

    private bool ItemForm()
    {
        return _kind is FormBagKind.DefaultTool or FormBagKind.CustomTool;
    }

    private void FormChecked(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (!ItemForm() || e.PropertyName != nameof(AdvancedTree.AdvancedRow.OnForm))
            return;

        if (sender is not AdvancedTree.AdvancedRow row || !row.OnForm)
            return;

        var next = 0;
        foreach (var item in Rows)
        {
            if (ReferenceEquals(item, row) || !item.OnForm)
                continue;

            if (item.FormOrder >= next)
                next = item.FormOrder + 1;
        }

        row.FormOrder = next;
    }

    private List<PropertyRecord> Records()
    {
        var records = new List<PropertyRecord>();
        foreach (var row in Rows)
        {
            if (AdvancedTree.Primitive(row.Name ?? "") || AdvancedTree.Primitive(row.OriginLabel ?? ""))
                continue;

            records.Add(ToRecord(row));
        }

        return records;
    }

    private List<PropertyDraft> Drafts()
    {
        var drafts = new List<PropertyDraft>();
        foreach (var row in Rows)
        {
            var origin = row.OriginLabel ?? "";
            if (AdvancedTree.Primitive(origin) && _kind is FormBagKind.NewInstance or FormBagKind.ExistingInstance)
                continue;
            if (origin.Length == 0)
                continue;

            drafts.Add(new PropertyDraft
            {
                Origin = origin,
                Row = ToRecord(row)
            });
        }

        return drafts;
    }

    private string Formula(string label)
    {
        return Find(label)?.Formula ?? "";
    }

    private AdvancedTree.AdvancedRow? Find(string label)
    {
        foreach (var row in Rows)
        {
            if (string.Equals(row.Name, label, StringComparison.Ordinal))
                return row;
        }

        return null;
    }

    private string JobPath()
    {
        return Path.Combine(_folder, "project.sqlite");
    }

    private static ComputeTarget TargetFor(FormBagKind kind, GeometryInstance? instance, string toolId)
    {
        if (kind == FormBagKind.ExistingInstance && instance is not null)
            return ComputeTarget.ForInstance(instance);

        if (kind is FormBagKind.DefaultTool or FormBagKind.CustomTool)
            return ComputeTarget.ForTool(toolId);

        return ComputeTarget.Empty;
    }

    private static AdvancedTree.AdvancedRow ToRow(PropertyRecord record)
    {
        return new AdvancedTree.AdvancedRow
        {
            Group = record.Group ?? "",
            Name = record.Label ?? "",
            OriginLabel = record.Label ?? "",
            Formula = record.Formula ?? "",
            InputUnits = record.InputUnits ?? "",
            OutputUnits = record.Units ?? "",
            Lock = record.Locked ? "True" : "False",
            Lightbulb = record.Input.ToString(CultureInfo.InvariantCulture),
            AdvancedGroup = record.AdvancedGroup ?? "",
            OrderIndex = record.OrderIndex,
            FormOrder = record.FormOrder,
            OnForm = record.OnForm != 0,
            FormWidth = record.FormWidth ?? "",
            FormHeight = record.FormHeight ?? "",
            FormX = record.FormX ?? "",
            FormY = record.FormY ?? "",
            FormLabelGap = record.FormLabelGap ?? "",
            FormLeadingGap = record.FormLeadingGap ?? "",
            ValueType = record.ValueType ?? ""
        };
    }

    private static PropertyRecord ToRecord(AdvancedTree.AdvancedRow row)
    {
        var locked = string.Equals(row.Lock, "True", StringComparison.OrdinalIgnoreCase);
        int.TryParse(row.Lightbulb, NumberStyles.Integer, CultureInfo.InvariantCulture, out var input);
        return new PropertyRecord
        {
            Group = row.Group ?? "",
            Label = row.Name ?? "",
            Formula = row.Formula ?? "",
            InputUnits = row.InputUnits ?? "",
            Units = row.OutputUnits ?? "",
            Locked = locked,
            Input = input,
            AdvancedGroup = row.AdvancedGroup ?? "",
            OrderIndex = row.OrderIndex,
            FormOrder = row.FormOrder,
            OnForm = row.OnForm ? 1 : 0,
            FormWidth = row.FormWidth ?? "",
            FormHeight = row.FormHeight ?? "",
            FormX = row.FormX ?? "",
            FormY = row.FormY ?? "",
            FormLabelGap = row.FormLabelGap ?? "",
            FormLeadingGap = row.FormLeadingGap ?? "",
            ValueType = row.ValueType ?? ""
        };
    }

    private static bool Fault(Exception error)
    {
        return error is InvalidOperationException
            or IOException
            or ArgumentException
            or DbException;
    }
}
