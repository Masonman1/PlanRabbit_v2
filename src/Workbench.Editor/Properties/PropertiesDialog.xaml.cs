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

    private readonly string _id;

    private readonly string _folder;

    private string _toolId = "";

    private string _itemType = "";

    private string _createdId = "";

    private GeometryInstance? _instance;

    private readonly FormView _form = new();

    private readonly AdvancedTree _advanced = new();

    private readonly InputView _input = new();

    private readonly FormBuilderView _builder = new();

    private FormSheet _sheet;

    private bool _ready;

    private PropertiesDialog(PropertiesTarget target, Window owner)
    {
        InitializeComponent();
        _id = target.Id ?? "";
        _folder = target.JobFolder ?? "";
        Rows = new ObservableCollection<AdvancedTree.AdvancedRow>();
        _sheet = new FormSheet(Rows, "", "");
        _kind = Classified(target);
        Target = GeometryPrimitive.Target.Empty;
        if (_kind is FormBagKind.NewInstance or FormBagKind.ExistingInstance)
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
        ShowForm();
    }

    internal ObservableCollection<AdvancedTree.AdvancedRow> Rows { get; }

    internal GeometryPrimitive.Target Target { get; private set; }

    internal static PropertiesOpenResult Show(Window owner, PropertiesTarget target)
    {
        var dialog = new PropertiesDialog(target, owner);
        var accepted = dialog.ShowDialog() == true;
        return new PropertiesOpenResult
        {
            Accepted = accepted,
            InstanceId = accepted ? dialog._createdId : ""
        };
    }

    internal void Recompute()
    {
        PropertyColumns.ApplyScale(Rows);
        var items = new List<(string? Name, string? Formula, string? InputUnits, string? OutputUnits, string? Type, int DecimalPlaces)>();
        foreach (var row in Rows)
            items.Add((row.Name, row.Formula, row.InputUnits, row.OutputUnits, row.Type, row.DecimalPlaces));

        var results = FormulaMath.Results(items, Target, _folder);
        foreach (var row in Rows)
        {
            var name = row.Name ?? "";
            row.Result = results.TryGetValue(name, out var text) ? text : "";
        }
    }

    private void FormClick(object sender, RoutedEventArgs e)
    {
        CommitViews();
        ShowForm();
    }

    private void AdvancedClick(object sender, RoutedEventArgs e)
    {
        CommitViews();
        _form.Visibility = Visibility.Collapsed;
        _input.Visibility = Visibility.Collapsed;
        _advanced.Visibility = Visibility.Visible;
        _builder.Visibility = Visibility.Collapsed;
        _advanced.Show(
            AdvancedKeys(),
            Rows,
            Target,
            _folder,
            Surface(),
            AllowedGroups(),
            new AppCatalog().CustomToolBag(_toolId),
            _form.NoteInstance);
    }

    private void InputClick(object sender, RoutedEventArgs e)
    {
        CommitViews();
        _form.Visibility = Visibility.Collapsed;
        _advanced.Visibility = Visibility.Collapsed;
        _builder.Visibility = Visibility.Collapsed;
        _input.Visibility = Visibility.Visible;
        _input.Show(
            InputKeys(),
            Rows,
            Target,
            _folder,
            _form.NoteInstance);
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
        _builder.Show(_sheet, Rows, BuilderKeys());
    }

    private void SaveClick(object sender, RoutedEventArgs e)
    {
        CommitViews();
        Focus();
        if (!_ready)
            return;

        while (true)
        {
            try
            {
                Write();
                break;
            }
            catch (Exception error) when (PropertyFault.Is(error) && ExternalFault.Is(error))
            {
                if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return;
            }
            catch (Exception error) when (PropertyFault.Is(error))
            {
                var message = string.IsNullOrEmpty(error.Message) ? "The value was not saved." : error.Message;
                MessageBox.Show(this, message, "Properties", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
        }

        DialogResult = true;
    }

    private void CommitViews()
    {
        _advanced.Commit();
        _input.Commit();
    }

    private void ShowForm()
    {
        _advanced.Visibility = Visibility.Collapsed;
        _input.Visibility = Visibility.Collapsed;
        _form.Visibility = Visibility.Visible;
        _builder.Visibility = Visibility.Collapsed;
        _form.Show(
            FormKeys(),
            _sheet,
            Target,
            _folder,
            Rows,
            "");
    }

    private IReadOnlyList<FormView.FormKey> FormKeys()
    {
        var keys = new List<FormView.FormKey>();
        if (Rows.Count == 0 || !TryContext(out var custom, out var groups))
            return keys;

        foreach (var row in Rows)
        {
            var name = row.Name ?? "";
            if (name.Length == 0)
                continue;

            if (!TryFormTargets(name, row.Group ?? "", custom, groups, out var value, out var layout))
                continue;

            keys.Add(new FormView.FormKey(name, value, layout));
        }

        return keys;
    }

    private IReadOnlyList<AdvancedTree.AdvancedKey> AdvancedKeys()
    {
        var keys = new List<AdvancedTree.AdvancedKey>();
        if (Rows.Count == 0 || !TryContext(out var custom, out var groups))
            return keys;

        foreach (var row in Rows)
        {
            var name = row.Name ?? "";
            if (name.Length == 0)
                continue;

            if (!TryFormTargets(name, row.Group ?? "", custom, groups, out var value, out _))
                continue;

            keys.Add(new AdvancedTree.AdvancedKey(name, value));
        }

        return keys;
    }

    private IReadOnlyList<InputView.InputKey> InputKeys()
    {
        var keys = new List<InputView.InputKey>();
        if (Rows.Count == 0 || !TryContext(out var custom, out var groups))
            return keys;

        foreach (var row in Rows)
        {
            var name = row.Name ?? "";
            if (name.Length == 0)
                continue;

            if (!TryFormTargets(name, row.Group ?? "", custom, groups, out var value, out _))
                continue;

            keys.Add(new InputView.InputKey(name, value));
        }

        return keys;
    }

    private bool TryContext(out bool custom, out Dictionary<string, string>? groups)
    {
        custom = false;
        groups = null;
        if (_kind is not (FormBagKind.NewInstance or FormBagKind.ExistingInstance))
            return true;

        while (true)
        {
            try
            {
                var catalog = new AppCatalog();
                custom = catalog.CustomToolBag(_toolId);
                groups = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var record in catalog.ReadToolProperties(_toolId))
                {
                    var name = record?.Name ?? "";
                    if (name.Length == 0 || groups.ContainsKey(name))
                        continue;

                    groups[name] = record?.Group ?? "";
                }

                return true;
            }
            catch (Exception error) when (PropertyFault.Is(error) && ExternalFault.Is(error))
            {
                if (ExternalFault.Show(this, error.Message, ExternalFault.Escape.Cancel) == ExternalFault.Choice.Retry)
                    continue;

                return false;
            }
            catch (Exception error) when (PropertyFault.Is(error))
            {
                return false;
            }
        }
    }

    private bool TryFormTargets(
        string name,
        string rowGroup,
        bool custom,
        Dictionary<string, string>? groups,
        out PropertyTarget value,
        out PropertyTarget layout)
    {
        if (_kind == FormBagKind.CustomTool)
        {
            value = TemplateTarget(_toolId);
            layout = value;
            return _toolId.Length > 0;
        }

        if (_kind == FormBagKind.DefaultTool)
        {
            if (rowGroup.Length == 0)
            {
                value = DefinitionTarget("");
                layout = value;
                return false;
            }

            value = DefinitionTarget(rowGroup);
            layout = value;
            return true;
        }

        if (custom)
        {
            layout = TemplateTarget(_toolId);
        }
        else
        {
            var group = "";
            if (groups is not null && groups.TryGetValue(name, out var found))
                group = found ?? "";

            if (group.Length == 0)
                group = rowGroup;

            if (group.Length == 0)
            {
                value = DefinitionTarget("");
                layout = value;
                return false;
            }

            layout = DefinitionTarget(group);
        }

        value = _kind == FormBagKind.NewInstance ? layout : InstanceTarget();
        return _kind is FormBagKind.NewInstance or FormBagKind.ExistingInstance;
    }

    private PropertyTarget TemplateTarget(string toolId)
    {
        return new PropertyTarget
        {
            Level = PropertyLevel.Template,
            Id = toolId ?? ""
        };
    }

    private PropertyTarget DefinitionTarget(string group)
    {
        return new PropertyTarget
        {
            Level = PropertyLevel.Definition,
            Id = group ?? ""
        };
    }

    private PropertyTarget InstanceTarget()
    {
        return new PropertyTarget
        {
            Level = PropertyLevel.Instance,
            Id = _id,
            JobFolder = _folder
        };
    }

    private void LoadRows()
    {
        var catalog = new AppCatalog();
        IReadOnlyList<PropertyRecord> source;
        if (_kind == FormBagKind.NewInstance)
        {
            if (_id.Length == 0 || !JobStore.TryCanonical(_folder, out _) || !JobStore.IsComplete(_folder))
            {
                SaveButton.IsEnabled = false;
                return;
            }

            _itemType = AppCatalog.CanonicalType(catalog.ReadItemKind(_id));
            if (_itemType.Length == 0)
            {
                SaveButton.IsEnabled = false;
                return;
            }

            _createdId = Guid.NewGuid().ToString("D");
            _toolId = _id;
            source = new GeometryStore(JobPath()).ReadInstanceSeed(DraftInstance(), catalog);
        }
        else if (_kind == FormBagKind.ExistingInstance)
        {
            if (_id.Length == 0 || !JobStore.TryCanonical(_folder, out _) || !JobStore.IsComplete(_folder))
            {
                SaveButton.IsEnabled = false;
                return;
            }

            var store = new GeometryStore(JobPath());
            var instance = store.LoadInstance(_id);
            if (instance is null || instance.Id.Length == 0)
            {
                SaveButton.IsEnabled = false;
                return;
            }

            _instance = instance;
            _toolId = instance.ToolId ?? "";
            source = store.ReadInstanceProperties(_id);
        }
        else if (_kind == FormBagKind.CustomTool)
        {
            if (_id.Length == 0 || catalog.ReadItemKind(_id).Length == 0)
            {
                SaveButton.IsEnabled = false;
                return;
            }

            _toolId = _id;
            source = catalog.ReadToolBag(_id);
        }
        else
        {
            var kind = catalog.ReadItemKind(_id);
            if (_id.Length == 0 || kind.Length == 0)
            {
                SaveButton.IsEnabled = false;
                return;
            }

            _toolId = _id;
            source = catalog.ReadTypeProperties(kind);
        }

            foreach (var record in source)
            {
                if (record is null || string.IsNullOrEmpty(record.Name))
                    continue;

                if (_kind is FormBagKind.NewInstance or FormBagKind.ExistingInstance
                    && GeometryPrimitive.Is(record.Name))
                    continue;

                Rows.Add(ToRow(record));
            }

            var grid = catalog.ReadFormGrid(_toolId);
            _sheet = new FormSheet(Rows, grid.Width, grid.Height);
            foreach (var row in Rows)
                row.PropertyChanged += FormChecked;

        Target = TargetFor();
        Recompute();
        _ready = true;
    }

    private void Write()
    {
        if (_kind == FormBagKind.NewInstance)
        {
            if (_createdId.Length == 0 || _folder.Length == 0)
                throw new InvalidOperationException("Job is not open.");

            new GeometryStore(JobPath()).WriteInstance(
                DraftInstance(),
                Formula(AppCatalog.ScaffoldName),
                Formula(AppCatalog.ScaffoldColor),
                Records());
            return;
        }

        if (_kind == FormBagKind.ExistingInstance)
        {
            if (_instance is null || _id.Length == 0 || _folder.Length == 0)
                throw new InvalidOperationException("Job is not open.");

            _form.WriteInstance();
            _advanced.WriteInstance();
            _input.WriteInstance();
            return;
        }

        _builder.WriteLayout();
        new AppCatalog().SaveTool(
            new ToolTemplate
            {
                Id = _id,
                IsDefault = _kind == FormBagKind.DefaultTool ? 1 : 0
            },
            Drafts(),
            _sheet.GridWidth,
            _sheet.GridHeight);
    }

    private IReadOnlyList<FormBuilderView.BuilderKey> BuilderKeys()
    {
        var keys = new List<FormBuilderView.BuilderKey>();
        if (!ItemForm() || Rows.Count == 0 || !TryContext(out var custom, out var groups))
            return keys;

        foreach (var row in Rows)
        {
            var name = row.Name ?? "";
            if (name.Length == 0)
                continue;

            if (!TryFormTargets(name, row.Group ?? "", custom, groups, out _, out var layout))
                continue;

            keys.Add(new FormBuilderView.BuilderKey(name, layout));
        }

        return keys;
    }

    private GeometryInstance DraftInstance()
    {
        return new GeometryInstance
        {
            Id = _createdId,
            ToolId = _id,
            Type = _itemType
        };
    }

    private bool ItemForm()
    {
        return _kind is FormBagKind.DefaultTool or FormBagKind.CustomTool;
    }

    private PropertySurface Surface()
    {
        if (_kind == FormBagKind.CustomTool)
            return PropertySurface.CustomTool;

        if (_kind == FormBagKind.DefaultTool)
            return PropertySurface.DefaultTool;

        return PropertySurface.Instance;
    }

    private IReadOnlyList<string> AllowedGroups()
    {
        if (_kind != FormBagKind.DefaultTool)
            return Array.Empty<string>();

        return AppCatalog.GroupsForType(new AppCatalog().ReadItemKind(_id));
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
            if (GeometryPrimitive.Is(row.Name ?? "") || GeometryPrimitive.Is(row.OriginName ?? ""))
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
            var origin = row.OriginName ?? "";
            var instance = _kind is FormBagKind.NewInstance or FormBagKind.ExistingInstance;
            if (GeometryPrimitive.Is(origin) && instance)
                continue;

            if (origin.Length == 0)
            {
                if (instance)
                    continue;

                var label = row.Name ?? "";
                if (label.Length == 0 || GeometryPrimitive.Is(label))
                    continue;

                drafts.Add(new PropertyDraft
                {
                    Origin = "",
                    Row = ToRecord(row)
                });
                continue;
            }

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

    private GeometryPrimitive.Target TargetFor()
    {
        if (_kind == FormBagKind.ExistingInstance && _instance is not null)
            return GeometryPrimitive.Target.Instance(_instance);

        if (_kind is FormBagKind.DefaultTool or FormBagKind.CustomTool)
            return GeometryPrimitive.Target.Item;

        return GeometryPrimitive.Target.Empty;
    }

    private static FormBagKind Classified(PropertiesTarget target)
    {
        if (target.Kind != FormBagKind.Item)
            return target.Kind;

        return new AppCatalog().CustomToolBag(target.Id ?? "")
            ? FormBagKind.CustomTool
            : FormBagKind.DefaultTool;
    }

    private static AdvancedTree.AdvancedRow ToRow(PropertyRecord record)
    {
        var row = new AdvancedTree.AdvancedRow
        {
            Group = record.Group ?? "",
            Name = record.Name ?? "",
            OriginName = record.Name ?? "",
            Formula = record.Formula ?? "",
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
            ValueType = record.ValueType ?? "",
            Type = record.Type ?? "",
            DecimalPlaces = record.DecimalPlaces,
            Hidden = record.Hidden
        };
        row.KeepUnits(record.InputUnits, record.Units);
        return row;
    }

    private static PropertyRecord ToRecord(AdvancedTree.AdvancedRow row)
    {
        var locked = string.Equals(row.Lock, "True", StringComparison.OrdinalIgnoreCase);
        int.TryParse(row.Lightbulb, NumberStyles.Integer, CultureInfo.InvariantCulture, out var input);
        return new PropertyRecord
        {
            Group = row.Group ?? "",
            Name = row.Name ?? "",
            Formula = row.Formula ?? "",
            InputUnits = row.StoredInputUnits,
            Units = row.StoredOutputUnits,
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
            ValueType = row.ValueType ?? "",
            Type = row.Type ?? "",
            DecimalPlaces = row.DecimalPlaces,
            Hidden = row.Hidden
        };
    }
}

internal enum FormBagKind
{
    Item,
    DefaultTool,
    CustomTool,
    NewInstance,
    ExistingInstance
}

internal readonly struct PropertiesTarget
{
    private PropertiesTarget(FormBagKind kind, string id, string jobFolder)
    {
        Kind = kind;
        Id = id ?? "";
        JobFolder = jobFolder ?? "";
    }

    internal FormBagKind Kind { get; }

    internal string Id { get; }

    internal string JobFolder { get; }

    internal static PropertiesTarget NewInstance(string itemId, string jobFolder)
    {
        return new PropertiesTarget(FormBagKind.NewInstance, itemId, jobFolder);
    }

    internal static PropertiesTarget ExistingInstance(string instanceId, string jobFolder)
    {
        return new PropertiesTarget(FormBagKind.ExistingInstance, instanceId, jobFolder);
    }

    internal static PropertiesTarget Item(string itemId)
    {
        return new PropertiesTarget(FormBagKind.Item, itemId, "");
    }
}

internal readonly struct PropertiesOpenResult
{
    internal bool Accepted { get; init; }

    internal string InstanceId { get; init; }
}
